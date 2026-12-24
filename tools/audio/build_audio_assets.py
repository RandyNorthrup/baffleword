# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build Baffleword's shipped audio: 48 kHz stereo Ogg Vorbis q6, loudness-matched, verified, credited.

Usage:
  python -I tools/audio/build_audio_assets.py --sfx-sources DIR [DIR ...] --music-sources DIR [DIR ...] \
      [--sounds-out DIR] [--music-out DIR] [--credits FILE] [--manifest FILE] [--only FILE ...]

A source is looked up in each --sfx-sources (or --music-sources) folder in turn. --only builds just the named
outputs (such as slowmo_use.ogg) and writes their rows to --manifest, leaving the credits file alone.

Inputs are listed in tools/audio/audio_sources.json and pinned by SHA-256. Needs numpy and an
ffmpeg build with libvorbis on PATH. Output is deterministic: ffmpeg runs with +bitexact and every
step is pure arithmetic.

Loudness (identical to the C# asset test, tests/Baffleword.Audio.Tests/AudioAssetTests.cs):
- K-weighting is the ITU-R BS.1770-4 48 kHz filter pair.
- Sound effects: "S100", the maximum K-weighted loudness of the mono fold over 100 ms windows
  (10 ms hop). Tiers: stinger -12, feedback -15, ui -18, subtle -23 LUFS, plus a per-file trim.
- Music: BS.1770-4 gated integrated loudness. Loops -20 LUFS, stingers -18 LUFS.
- Every file decodes with a sample peak at or below -1 dBFS (mastered to -1.5 dBTP before encoding).

Processing:
- Resampling to 48 kHz is FFT-exact: periodic for whole-file loops (the seam stays continuous and
  the loop length is an exact frame count), zero-padded for one-shots.
- One-shots: optional layering, mono fold unless the pick is a genuinely stereo stinger or whoosh,
  edge trim at -60 dBFS (3 ms pre-roll, 20 ms tail), 1-2 ms raised-cosine fade-in, 15 ms fade-out,
  then static gain to the tier with at most 6 dB of look-ahead limiting.
- Loops: no trim, fade or limiting; static gain only.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import subprocess
import sys
from pathlib import Path

import numpy as np

SR = 48000
CEILING_DBTP = -1.5          # pre-encode true-peak ceiling; Vorbis overshoot stays under -1 dBFS
DECODED_PEAK_MAX_DBFS = -1.0
SILENCE_DBFS = -60.0
PREROLL_MS = 3.0
TAIL_PAD_MS = 20.0
FADE_IN_MS = 2.0
FADE_OUT_MS = 15.0
MAX_LIMIT_DB = 6.0
LIMIT_LOOKAHEAD_MS = 1.5
LIMIT_RELEASE_MS = 25.0
VORBIS_QUALITY = "6"

TIERS = {"stinger": -12.0, "feedback": -15.0, "ui": -18.0, "subtle": -23.0}

# ITU-R BS.1770-4 K-weighting at 48 kHz: high-shelf pre-filter, then RLB high-pass.
K_SHELF = ((1.53512485958697, -2.69169618940638, 1.19839281085285), (1.0, -1.69065929318241, 0.73248077421585))
K_HIGHPASS = ((1.0, -2.0, 1.0), (1.0, -1.99004745483398, 0.99007225036621))
K_IR_LENGTH = 65536


def _biquad_impulse(n: int) -> np.ndarray:
    """Impulse response of the K-weighting cascade (exact to float64 within K_IR_LENGTH)."""
    x = [0.0] * n
    x[0] = 1.0
    for (b, a) in (K_SHELF, K_HIGHPASS):
        y = [0.0] * n
        x1 = x2 = y1 = y2 = 0.0
        for i in range(n):
            xi = x[i]
            yi = b[0] * xi + b[1] * x1 + b[2] * x2 - a[1] * y1 - a[2] * y2
            x2, x1, y2, y1 = x1, xi, y1, yi
            y[i] = yi
        x = y
    return np.array(x)


K_IR = _biquad_impulse(K_IR_LENGTH)


def k_filter(x: np.ndarray) -> np.ndarray:
    """K-weight a 1-D signal (zero initial state) by FFT convolution with the cascade's impulse response."""
    n = len(x)
    size = 1 << int(math.ceil(math.log2(n + K_IR_LENGTH)))
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(K_IR, size), size)
    return y[:n]


def s100(stereo: np.ndarray) -> float:
    mono = 0.5 * (stereo[:, 0] + stereo[:, 1])
    sq = k_filter(mono) ** 2
    win, hop = SR // 10, SR // 100
    if len(sq) <= win:
        ms = float(np.mean(sq))
    else:
        cs = np.concatenate([[0.0], np.cumsum(sq)])
        starts = np.arange(0, len(sq) - win + 1, hop)
        ms = float(np.max((cs[starts + win] - cs[starts]) / win))
    return -0.691 + 10 * math.log10(max(ms, 1e-20))


def integrated(stereo: np.ndarray) -> float:
    """BS.1770-4 gated integrated loudness of a stereo signal."""
    block, hop = SR * 4 // 10, SR // 10
    filtered = [k_filter(stereo[:, c]) ** 2 for c in range(stereo.shape[1])]
    n = len(filtered[0])
    if n < block:
        energies = np.array([sum(float(np.mean(f)) for f in filtered)])
    else:
        starts = np.arange(0, n - block + 1, hop)
        energies = np.zeros(len(starts))
        for f in filtered:
            cs = np.concatenate([[0.0], np.cumsum(f)])
            energies += (cs[starts + block] - cs[starts]) / block
    loud = -0.691 + 10 * np.log10(np.maximum(energies, 1e-20))
    kept = energies[loud > -70.0]
    if len(kept) == 0:
        return -70.0
    relative = -0.691 + 10 * math.log10(float(np.mean(kept))) - 10.0
    gated = energies[(loud > -70.0) & (loud > relative)]
    return -0.691 + 10 * math.log10(float(np.mean(gated)))


def true_peak_db(stereo: np.ndarray, factor: int = 4) -> float:
    n = len(stereo)
    pad = np.concatenate([stereo, np.zeros((256, stereo.shape[1]))])
    up = np.fft.irfft(np.fft.rfft(pad, axis=0), (n + 256) * factor, axis=0) * factor
    return 20 * math.log10(max(float(np.max(np.abs(up))), 1e-12))


def sample_peak_db(stereo: np.ndarray) -> float:
    return 20 * math.log10(max(float(np.max(np.abs(stereo))), 1e-12))


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def decode(path: Path) -> tuple[np.ndarray, int]:
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
                          "stream=sample_rate,channels", "-of", "json", str(path)],
                         capture_output=True, text=True, check=True).stdout
    stream = json.loads(out)["streams"][0]
    channels, rate = int(stream["channels"]), int(stream["sample_rate"])
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-acodec", "pcm_f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype="<f4").astype(np.float64).reshape(-1, channels)
    if channels == 1:
        x = np.repeat(x, 2, axis=1)
    elif channels > 2:
        x = x[:, :2]
    return x, rate


def _fft_resample(x: np.ndarray, m: int, taper: bool) -> np.ndarray:
    n = len(x)
    spectrum = np.fft.rfft(x, axis=0)
    out = np.zeros((m // 2 + 1, x.shape[1]), dtype=complex)
    k = min(len(spectrum), len(out))
    out[:k] = spectrum[:k]
    if m > n and n % 2 == 0:
        out[n // 2] *= 0.5  # split the source Nyquist bin between the two new halves
    if taper:
        edge = int(0.94 * len(out))
        w = np.ones(len(out))
        w[edge:] = 0.5 + 0.5 * np.cos(np.pi * (np.arange(edge, len(out)) - edge) / (len(out) - edge))
        out *= w[:, None]
    return np.fft.irfft(out, m, axis=0) * (m / n)


def resample(x: np.ndarray, rate: int, periodic: bool) -> np.ndarray:
    if rate == SR:
        return x
    n = len(x)
    length = int(round(n * SR / rate))
    if periodic:
        return _fft_resample(x, length, taper=rate > SR)
    g = math.gcd(rate, SR)
    q, p = rate // g, SR // g
    pad = int(math.ceil(8192 / q)) * q
    extra = (-(n + 2 * pad)) % q
    padded = np.concatenate([np.zeros((pad, 2)), x, np.zeros((pad + extra, 2))])
    y = _fft_resample(padded, len(padded) // q * p, taper=rate > SR)
    start = pad // q * p
    return y[start:start + length]


def raised_cosine(n: int, rising: bool) -> np.ndarray:
    ramp = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, n)) if n > 0 else np.zeros(0)
    return ramp if rising else ramp[::-1]


def trim_edges(x: np.ndarray) -> np.ndarray:
    env = np.max(np.abs(x), axis=1)
    idx = np.nonzero(env > 10 ** (SILENCE_DBFS / 20))[0]
    if len(idx) == 0:
        return x
    start = max(0, int(idx[0]) - int(PREROLL_MS / 1000 * SR))
    end = min(len(x), int(idx[-1]) + 1 + int(TAIL_PAD_MS / 1000 * SR))
    y = x[start:end].copy()
    n_in = int((FADE_IN_MS if start > 0 else 1.0) / 1000 * SR)
    y[:n_in] *= raised_cosine(n_in, True)[:, None]
    n_out = min(len(y), int(FADE_OUT_MS / 1000 * SR))
    y[-n_out:] *= raised_cosine(n_out, False)[:, None]
    return y


def limit(x: np.ndarray, ceiling_lin: float) -> np.ndarray:
    """Look-ahead peak limiter (stereo-linked): min filter, moving average, exponential release."""
    la = max(2, int(LIMIT_LOOKAHEAD_MS / 1000 * SR))
    need = np.minimum(1.0, ceiling_lin / np.maximum(np.max(np.abs(x), axis=1), 1e-12))
    pad = np.concatenate([np.ones(la), need, np.ones(la)])
    mn = np.min(np.lib.stride_tricks.sliding_window_view(pad, 2 * la + 1), axis=1)
    sm = np.convolve(np.concatenate([np.ones(la), mn, np.ones(la)]), np.ones(la) / la, mode="same")[la:-la]
    sm = np.minimum(sm, mn)
    rel = math.exp(-1.0 / (LIMIT_RELEASE_MS / 1000 * SR))
    g = np.empty_like(sm)
    cur = 1.0
    for i, t in enumerate(sm.tolist()):
        cur = t if t < cur else t + (cur - t) * rel
        g[i] = cur
    return x * g[:, None]


def master_one_shot(x: np.ndarray, target: float) -> tuple[np.ndarray, dict]:
    ceiling_lin = 10 ** ((CEILING_DBTP - 0.3) / 20)
    gain_db = target - s100(x)
    out = x * 10 ** (gain_db / 20)
    over = 0.0
    for _ in range(12):
        y = x * 10 ** (gain_db / 20)
        over = true_peak_db(y) - CEILING_DBTP
        if over <= 0:
            out = y
            break
        if over > MAX_LIMIT_DB:
            gain_db -= over - MAX_LIMIT_DB
            over = MAX_LIMIT_DB
            out = limit(x * 10 ** (gain_db / 20), ceiling_lin)
            break
        out = limit(y, ceiling_lin)
        short = target - s100(out)
        if short <= 0.1:
            break
        gain_db += short
    tp = true_peak_db(out)
    if tp > CEILING_DBTP:
        out = out * 10 ** ((CEILING_DBTP - tp) / 20)
    return out, {"static_gain_db": round(gain_db, 2), "limiter_gr_db": round(max(0.0, over), 2)}


def encode(x: np.ndarray, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", VORBIS_QUALITY, "-map_metadata", "-1", "-fflags", "+bitexact",
                    "-flags:a", "+bitexact", str(path)],
                   input=x.astype("<f4").tobytes(), check=True)


def encode_verified(x: np.ndarray, path: Path) -> tuple[np.ndarray, np.ndarray, float]:
    """Encode; if the decoded file peaks above -1 dBFS, lower the gain and encode again.

    Returns the encoder input (the exact frames the file holds), the ffmpeg decode and the trim
    applied. ffmpeg's Ogg
    demuxer mis-trims very short Vorbis streams (it drops or pads up to a block), so the decode
    here only screens peaks; the C# asset test re-checks every file with NVorbis, which the game
    uses and which honors the end granule exactly.
    """
    trim = 0.0
    for _ in range(6):
        y = x * 10 ** (trim / 20)
        encode(y, path)
        decoded, rate = decode(path)
        if rate != SR:
            raise RuntimeError(f"{path.name}: decoded at {rate} Hz, expected {SR}")
        if len(x) >= SR and len(decoded) != len(x):
            raise RuntimeError(f"{path.name}: decoded {len(decoded)} frames, expected {len(x)}")
        peak = sample_peak_db(decoded)
        if peak <= DECODED_PEAK_MAX_DBFS - 0.1:
            return y, decoded, trim
        trim -= peak - DECODED_PEAK_MAX_DBFS + 0.2
    raise RuntimeError(f"{path.name}: could not keep the decoded peak under {DECODED_PEAK_MAX_DBFS} dBFS")


def seam_report(x: np.ndarray) -> dict:
    """Loop-seam continuity of a whole-file loop: the jump across end->start against typical steps."""
    steps = np.abs(np.diff(x, axis=0))
    typical = float(np.median(steps)) + 1e-9
    jump = float(np.max(np.abs(x[0] - x[-1])))
    w = SR // 20
    tail = 20 * math.log10(float(np.sqrt(np.mean(x[-w:] ** 2))) + 1e-12)
    head = 20 * math.log10(float(np.sqrt(np.mean(x[:w] ** 2))) + 1e-12)
    return {"jump_vs_typical_step": round(jump / typical, 2), "tail_50ms_rms_dbfs": round(tail, 1),
            "head_50ms_rms_dbfs": round(head, 1), "level_step_db": round(head - tail, 1)}


def check_source(roots: Path | list[Path], rel: str, digest: str) -> Path:
    roots = roots if isinstance(roots, list) else [roots]
    path = next((root / rel for root in roots if (root / rel).is_file()), roots[0] / rel)
    actual = sha256(path)
    if actual != digest:
        raise RuntimeError(f"{rel}: SHA-256 {actual} does not match the pinned {digest}")
    return path


def build_one_shot(pick: dict, root: Path, out_dir: Path) -> dict:
    target = TIERS[pick["tier"]] + float(pick.get("trim_db", 0.0))
    layers = []
    sources = []
    for layer in pick["layers"]:
        x, rate = decode(check_source(root, layer["source"], layer["sha256"]))
        source = {"path": layer["source"], "sha256": layer["sha256"], "rate": rate,
                  "offset_ms": float(layer.get("offset_ms", 0.0)), "gain_db": float(layer.get("gain_db", 0.0))}
        for key in ("end_ms", "fade_out_ms"):
            if key in layer:
                source[key] = float(layer[key])
        sources.append(source)
        if "end_ms" in layer:
            x = x[:int(layer["end_ms"] / 1000 * rate)].copy()
        if "fade_out_ms" in layer:
            n = min(len(x), int(layer["fade_out_ms"] / 1000 * rate))
            x[-n:] *= raised_cosine(n, False)[:, None]
        if not pick["stereo"]:
            mono = 0.5 * (x[:, 0] + x[:, 1])
            x = np.stack([mono, mono], axis=1)
        x = resample(x, rate, periodic=pick.get("loop", False)) * 10 ** (float(layer.get("gain_db", 0.0)) / 20)
        layers.append((int(round(float(layer.get("offset_ms", 0.0)) / 1000 * SR)), x, rate))
    length = max(offset + len(x) for offset, x, _ in layers)
    mix = np.zeros((length, 2))
    for offset, x, _ in layers:
        mix[offset:offset + len(x)] += x
    if "compressor" in pick:
        processed = subprocess.run(
            ["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-",
             "-af", pick["compressor"], "-f", "f32le", "-"],
            input=mix.astype("<f4").tobytes(), capture_output=True, check=True)
        mix = np.frombuffer(processed.stdout, dtype="<f4").astype(np.float64).reshape(-1, 2)
    if pick.get("loop"):
        gain = min(target - s100(mix), CEILING_DBTP - true_peak_db(mix))
        mastered = mix * 10 ** (gain / 20)
        info = {"static_gain_db": gain, "limiter_gr_db": 0, "loop": True}
    else:
        mastered, info = master_one_shot(trim_edges(mix), target)
    path = out_dir / pick["output"]
    encoded, decoded, trim = encode_verified(mastered, path)
    return {
        "file": f"Sounds/{pick['output']}", "event": pick["event"], "tier": pick["tier"], "target_lufs": target,
        "frames": len(encoded), "duration_ms": round(len(encoded) / SR * 1000, 1),
        "s100_lufs": round(s100(encoded), 2), "true_peak_dbtp": round(true_peak_db(encoded), 2),
        "decoded_peak_dbfs": round(sample_peak_db(decoded), 2), **info, "post_encode_trim_db": round(trim, 2),
        "mono_folded": not pick["stereo"], "sources": sources,
        "sha256": sha256(path), "bytes": path.stat().st_size,
    }


def build_music(pick: dict, root: Path, out_dir: Path) -> dict:
    x, rate = decode(check_source(root, pick["source"], pick["sha256"]))
    loop = pick["kind"] == "loop"
    x = resample(x, rate, periodic=loop)
    if not loop:
        env = np.max(np.abs(x), axis=1)
        idx = np.nonzero(env > 10 ** (-70.0 / 20))[0]
        end = min(len(x), int(idx[-1]) + 1 + SR // 50)
        x = x[:end].copy()
        n_out = min(len(x), SR // 20)
        x[-n_out:] *= raised_cosine(n_out, False)[:, None]
    target = float(pick["target_lufs"])
    gain_db = target - integrated(x)
    y = x * 10 ** (gain_db / 20)
    tp = true_peak_db(y)
    if tp > CEILING_DBTP:
        gain_db -= tp - CEILING_DBTP
        y = x * 10 ** (gain_db / 20)
    path = out_dir / pick["output"]
    encoded, decoded, trim = encode_verified(y, path)
    row = {
        "file": f"Music/{pick['output']}", "event": pick["event"], "kind": pick["kind"], "target_lufs": target,
        "frames": len(encoded), "duration_s": round(len(encoded) / SR, 3),
        "integrated_lufs": round(integrated(decoded), 2), "decoded_peak_dbfs": round(sample_peak_db(decoded), 2),
        "true_peak_dbtp": round(true_peak_db(encoded), 2), "static_gain_db": round(gain_db, 2),
        "post_encode_trim_db": round(trim, 2),
        "sources": [{"path": pick["source"], "sha256": pick["sha256"], "rate": rate}],
        "sha256": sha256(path), "bytes": path.stat().st_size,
    }
    if loop:
        row["loop_start_frame"] = 0
        row["loop_end_frame"] = len(encoded)
        row["loop"] = pick.get("loop", "whole file")
        row["seam"] = seam_report(decoded)
    return row


def modification_text(row: dict, source: dict) -> str:
    """The exact changes made to one source file in one shipped file."""
    parts = []
    if source["rate"] != SR:
        parts.append(f"resampled from {source['rate'] / 1000:g} kHz to 48 kHz")
    if row["file"].startswith("Sounds/"):
        if "end_ms" in source:
            parts.append(f"first {source['end_ms']:g} ms used with a {source.get('fade_out_ms', 0):g} ms fade-out")
        if len(row["sources"]) > 1:
            others = len(row["sources"]) - 1
            parts.append(f"layered with {others} other source{'s' if others > 1 else ''} "
                         f"at +{source['offset_ms']:g} ms and {source['gain_db']:+g} dB")
        if row["mono_folded"]:
            parts.append("mono-folded")
        parts.append("whole-file seamless loop" if row.get("loop") else "trimmed and faded")
        parts.append(f"loudness-normalized to {row['target_lufs']:g} LUFS (100 ms max)")
        if row["limiter_gr_db"] > 0:
            parts.append(f"peak-limited by {row['limiter_gr_db']:g} dB")
    else:
        if row["kind"] == "stinger":
            parts.append("trailing silence trimmed")
        parts.append(f"loudness-normalized to {row['target_lufs']:g} LUFS integrated")
    parts.append("converted to 48 kHz stereo Ogg Vorbis q6")
    return ", ".join(parts)


def write_credits(spec: dict, rows: list[dict], path: Path) -> None:
    uses: dict[str, list[tuple[dict, dict]]] = {}
    for pick, row in rows:
        works = [layer["work"] for layer in pick["layers"]] if "layers" in pick else [pick["work"]]
        for work_id, source in zip(works, row["sources"], strict=True):
            uses.setdefault(work_id, []).append((row, source))
    entries = []
    for work_id, work in spec["works"].items():
        if work_id not in uses:
            continue
        files = sorted({row["file"] for row, _ in uses[work_id]})
        details = "; ".join(sorted({f"{row['file']} ({row['event']}) from {Path(source['path']).name}: "
                                    f"{modification_text(row, source)}" for row, source in uses[work_id]}))
        entries.append({
            "category": work["category"], "title": work["title"], "author": work["author"],
            "source": work["source"], "license": work["license"], "licenseUrl": work["licenseUrl"],
            "attribution": work["attribution"], "aiGenerated": bool(work.get("aiGenerated", False)),
            "notes": f"{details}. Provenance: {work['provenance']}.",
            "files": files,
        })
    entries.sort(key=lambda e: (0 if e["category"] == "Music" else 1, e["title"].lower()))
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(entries, indent=2, ensure_ascii=True) + "\n", encoding="utf-8", newline="\n")


def main() -> int:
    repo = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--sfx-sources", type=Path, nargs="+", required=True)
    parser.add_argument("--music-sources", type=Path, nargs="+", required=True)
    parser.add_argument("--sounds-out", type=Path, default=repo / "src/Baffleword.App/Assets/Sounds")
    parser.add_argument("--music-out", type=Path, default=repo / "src/Baffleword.App/Assets/Music")
    parser.add_argument("--credits", type=Path, default=repo / "src/Baffleword.App/Assets/Credits/audio.json")
    parser.add_argument("--manifest", type=Path, default=repo / "artifacts/audio/asset-manifest.json")
    parser.add_argument("--only", nargs="+", metavar="FILE", help="build only these outputs; the credits file is left alone")
    args = parser.parse_args()

    spec = json.loads((Path(__file__).parent / "audio_sources.json").read_text(encoding="utf-8"))
    only = set(args.only or [])
    unknown = only - {pick["output"] for pick in spec["sfx"] + spec["music"]}
    if unknown:
        parser.error(f"--only names outputs that aren't in audio_sources.json: {sorted(unknown)}")
    rows = []
    for pick in spec["sfx"]:
        if only and pick["output"] not in only:
            continue
        row = build_one_shot(pick, args.sfx_sources, args.sounds_out)
        print(json.dumps(row), flush=True)
        rows.append((pick, row))
    for pick in spec["music"]:
        if only and pick["output"] not in only:
            continue
        row = build_music(pick, args.music_sources, args.music_out)
        print(json.dumps(row), flush=True)
        rows.append((pick, row))

    if not only:
        write_credits(spec, rows, args.credits)
    args.manifest.parent.mkdir(parents=True, exist_ok=True)
    args.manifest.write_text(json.dumps([row for _, row in rows], indent=2) + "\n", encoding="utf-8", newline="\n")
    total = sum(row["bytes"] for _, row in rows)
    print(f"{len(rows)} files, {total} bytes", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
