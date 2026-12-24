# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build the game's sprite sheets from a manifest, or check that the shipped sheets are exactly what it builds.

Usage:
  python -I tools/art-pipeline/build_sprites.py MANIFEST.json --art ART_ROOT [--out SPRITES_DIR]
  python -I tools/art-pipeline/build_sprites.py MANIFEST.json --art ART_ROOT --check [--out SPRITES_DIR]

A manifest (JSON) lists the sheets to ship, each by its folder in the art library (the wave format: <name>_sheet.png,
a uniform grid of frames in row-major order, and <name>.json), the SHA-256 of both files, its scale (1: the painted
size), the pack it loads with (null: always loaded) and, optionally, named segments the game plays ("segments":
{"calm": [7, 16]}, frames counted from 1, as the engine reads a set of segments none of which starts at 0; a source
that names segments of its own is refused, so a segment is never set twice), optionally the frames it keeps
("frames": [1] ships the source's first frame alone, as a still; counted from 1, in the order listed), and, optionally,
the layer the game
draws it in ("layer": "under_letter" for a tile's skin, or null for above the tiles), in place of a source's own note
about where it is drawn. The build:
  1. checks both sources against their pinned SHA-256, the PNG's magic bytes and full decode, its RGBA mode and that
     its size is exactly the frame grid (columns x frame width by rows x frame height);
  2. trims every frame to the box of its visible pixels (alpha above 0) plus a 2 px transparent margin, and records
     where that box sits in the frame (an empty frame keeps no pixels);
  3. packs the trimmed frames into pages of at most 4096 px a side (rows by height, a 4 px transparent gutter around
     every frame, so filtered and mipmapped drawing never bleeds between frames), clearing the color under fully
     transparent pixels;
  4. writes each page as high-quality WebP with an exact alpha channel, carrying its source's SHA-256 in XMP, and
     the sheet's JSON: the source's keys as they were, with "image" replaced by "atlas" (the pages and, per frame,
     [page, x, y, width, height, x in frame, y in frame]), "source_sha256", "pack" and the manifest's "segments" and
     "layer";
  5. refuses a file over 50 MB and a frame that can't fit a page, naming the sheet.
--check builds into a temporary folder and compares every file of every sheet byte for byte with <out>/<name>, so a
shipped sheet is known to come from its manifest. The output is deterministic: the same sources, manifest and pinned
Pillow (with its libwebp) give the same bytes.
"""

from __future__ import annotations

import argparse
import ctypes
import filecmp
import io
import json
import os
import re
import shutil
import sys
import tempfile
from dataclasses import dataclass
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
from PIL import Image, ImageFilter                      # noqa: E402

from art_common import REPO, ArtError, load_image, sha256_bytes, sha256_file  # noqa: E402

SPRITES_DIR = REPO / "src" / "Baffleword.App" / "Assets" / "Sprites"
MAX_PAGE = 4096
MARGIN = 2
GUTTER = 4
MAX_FILE_BYTES = 50 * 1000 * 1000
# A page at this quality can't be told from its source at two and a half times its size, and takes a quarter of the room.
WEBP_QUALITY = 92
WEBP_ALPHA_QUALITY = 100
WEBP_METHOD = 4
_SHA256 = re.compile(r"[0-9a-f]{64}")
_NAME = re.compile(r"[a-z0-9]+(_[a-z0-9]+)*")
_PACK = re.compile(r"[a-z0-9]+(-[a-z0-9]+)*")
_COLOR = re.compile(r"#[0-9a-fA-F]{6}")
SHEET_KEYS = {"name", "source", "png", "json", "scale", "pack", "segments", "layer", "rim", "frames", "aura"}
AURA_KEYS = {"color", "strength_min", "strength_max", "pulse_period_ms", "spread_px", "blur_px"}
AURA_SCALE = 2
LAYERS = {None, "under_letter"}


@dataclass(frozen=True)
class Frame:
    """A trimmed frame: its pixels and where its box sits in the frame (an empty frame has no pixels)."""

    index: int
    pixels: np.ndarray | None
    x: int
    y: int


@dataclass(frozen=True)
class Placed:
    """A frame's place in a page."""

    page: int
    x: int
    y: int


def below_normal() -> None:
    """Runs the build at below-normal priority on Windows, so a shared machine stays responsive."""
    if os.name == "nt":
        ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(), 0x4000)


def read_manifest(path: Path) -> list[dict]:
    """Reads and checks a sprite manifest, naming every problem at once."""
    try:
        manifest = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise ArtError(f"cannot read the sprite manifest {path}: {error}") from error
    problems = []
    if manifest.get("schema") != 1:
        problems.append("the manifest's schema must be 1")
    sheets = manifest.get("sheets")
    if not isinstance(sheets, list) or not sheets:
        problems.append("the manifest lists no sheets")
        sheets = []
    names = set()
    for index, sheet in enumerate(sheets):
        where = f"sheet {index + 1} ({sheet.get('name') if isinstance(sheet, dict) else '?'})"
        if not isinstance(sheet, dict):
            problems.append(f"{where} is not an object")
            continue
        unknown = set(sheet) - SHEET_KEYS
        if unknown:
            problems.append(f"{where} has unknown keys {sorted(unknown)}")
        name = sheet.get("name")
        if not isinstance(name, str) or not _NAME.fullmatch(name):
            problems.append(f"{where}: the name must be lower-case words joined by underscores")
        elif name in names:
            problems.append(f"{where}: '{name}' is listed twice")
        else:
            names.add(name)
        if not isinstance(sheet.get("source"), str) or not sheet["source"]:
            problems.append(f"{where}: the source folder is missing")
        for kind in ("png", "json"):
            pinned = sheet.get(kind)
            if not isinstance(pinned, dict) or not _SHA256.fullmatch(str(pinned.get("sha256", ""))):
                problems.append(f"{where}: the {kind} needs its sha256")
        if sheet.get("scale", 1) != 1:
            problems.append(f"{where}: only the painted size (scale 1) is supported")
        pack = sheet.get("pack")
        if pack is not None and (not isinstance(pack, str) or not _PACK.fullmatch(pack)):
            problems.append(f"{where}: the pack must be null or lower-case words joined by hyphens")
        segments = sheet.get("segments", {})
        if not isinstance(segments, dict) or not all(
                isinstance(key, str) and _NAME.fullmatch(key) and isinstance(value, list) and len(value) == 2
                and all(isinstance(frame, int) and not isinstance(frame, bool) for frame in value)
                and 1 <= value[0] <= value[1]
                for key, value in segments.items()):
            problems.append(f"{where}: the segments must name [first, last] frames, counted from 1")
        if sheet.get("layer") not in LAYERS:
            problems.append(f"{where}: the layer must be null or \"under_letter\"")
        rim = sheet.get("rim")
        if rim is not None and not (
                isinstance(rim, dict) and set(rim) <= {"color", "width", "opacity"}
                and isinstance(rim.get("color"), str) and _COLOR.fullmatch(rim["color"])
                and isinstance(rim.get("width"), int) and not isinstance(rim.get("width"), bool) and 1 <= rim["width"] <= 4
                and isinstance(rim.get("opacity", 1), (int, float)) and 0 < rim.get("opacity", 1) <= 1):
            problems.append(f"{where}: the rim needs a #rrggbb color, a width of 1 to 4 px and an opacity above 0 and at most 1")
        aura = sheet.get("aura")
        if aura is not None and not (
                isinstance(aura, dict) and set(aura) == AURA_KEYS
                and isinstance(aura["color"], str) and _COLOR.fullmatch(aura["color"])
                and all(isinstance(aura[key], (int, float)) and not isinstance(aura[key], bool) for key in AURA_KEYS - {"color"})
                and 0 <= aura["strength_min"] <= aura["strength_max"] <= 1 and aura["pulse_period_ms"] > 0
                and isinstance(aura["spread_px"], int) and aura["spread_px"] >= 1 and aura["blur_px"] > 0):
            problems.append(f"{where}: the aura needs a #rrggbb color, strengths from 0 to 1 (the least first), a pulse "
                            "period and a spread and blur in px")
        frames = sheet.get("frames")
        if frames is not None and not (
                isinstance(frames, list) and frames and len(set(frames)) == len(frames)
                and all(isinstance(frame, int) and not isinstance(frame, bool) and frame >= 1 for frame in frames)):
            problems.append(f"{where}: the frames must list frames counted from 1, each once")
    if problems:
        raise ArtError("the sprite manifest has problems:\n  " + "\n  ".join(problems))
    return sheets


def read_source(art: Path, sheet: dict) -> tuple[dict, np.ndarray, str, str]:
    """Reads a sheet's JSON and PNG from the art library, checking their pinned hashes and the frame grid."""
    name = sheet["name"]
    folder = Path(art) / sheet["source"]
    json_path = folder / f"{name}.json"
    png_path = folder / f"{name}_sheet.png"
    try:
        json_bytes = json_path.read_bytes()
    except OSError as error:
        raise ArtError(f"{name}: cannot read {json_path}: {error}") from error
    json_sha = sha256_bytes(json_bytes)
    if json_sha != sheet["json"]["sha256"]:
        raise ArtError(f"{name}: {json_path.name} has sha256 {json_sha}, not the pinned {sheet['json']['sha256']}")
    source = load_image(png_path, formats=("PNG",))
    if source.sha256 != sheet["png"]["sha256"]:
        raise ArtError(f"{name}: {png_path.name} has sha256 {source.sha256}, not the pinned {sheet['png']['sha256']}")
    meta = json.loads(json_bytes.decode("utf-8"))
    if source.image.mode != "RGBA":
        raise ArtError(f"{name}: {png_path.name} is {source.image.mode}, not RGBA")
    width, height = meta.get("frame_width", 0), meta.get("frame_height", 0)
    columns, count = meta.get("columns", 0), meta.get("frame_count", 0)
    if min(width, height, columns, count) <= 0:
        raise ArtError(f"{name}: the JSON needs a positive frame size, column count and frame count")
    rows = meta.get("rows") or -(-count // columns)
    if rows * columns < count:
        raise ArtError(f"{name}: {rows} rows of {columns} can't hold {count} frames")
    if source.image.size != (columns * width, rows * height):
        raise ArtError(f"{name}: the image is {source.image.size[0]}x{source.image.size[1]}, not its frame grid "
                       f"{columns * width}x{rows * height}")
    return meta, np.asarray(source.image, dtype=np.uint8).copy(), source.sha256, json_sha


def add_rim(rgba: np.ndarray, meta: dict, rim: dict) -> np.ndarray:
    """Lines each frame's art with a rim of one color behind it (dark art on dark tiles): every pixel within the rim's
    width of an art pixel takes the rim, and the art is drawn over it. Each frame on its own, so no rim crosses into the
    next."""
    width, height, columns = meta["frame_width"], meta["frame_height"], meta["columns"]
    reach = rim["width"]
    colour = np.array([int(rim["color"][i:i + 2], 16) for i in (1, 3, 5)], dtype=np.float64)
    strength = float(rim.get("opacity", 1))
    out = rgba.copy()
    for index in range(meta["frame_count"]):
        left, top = (index % columns) * width, (index // columns) * height
        cell = rgba[top:top + height, left:left + width].astype(np.float64)
        alpha = cell[..., 3] / 255.0
        covered = np.pad(alpha > 0, reach)
        grown = np.zeros(alpha.shape, dtype=bool)
        for dy in range(-reach, reach + 1):
            for dx in range(-reach, reach + 1):
                if dx * dx + dy * dy <= reach * reach:
                    grown |= covered[reach + dy:reach + dy + height, reach + dx:reach + dx + width]
        under = grown * strength
        total = alpha + under * (1 - alpha)
        shown = total > 0
        rgb = np.zeros_like(cell[..., :3])
        rgb[shown] = (cell[..., :3][shown] * alpha[shown, None] + colour * (under * (1 - alpha))[shown, None]) / total[shown, None]
        lined = np.zeros(cell.shape, dtype=np.uint8)
        lined[..., :3] = np.rint(rgb).clip(0, 255).astype(np.uint8)
        lined[..., 3] = np.rint(total * 255).clip(0, 255).astype(np.uint8)
        out[top:top + height, left:left + width] = lined
    return out


def aura_pad(aura: dict) -> int:
    """How far, in source pixels, the glow reaches past the art: its spread and three of its blur's sigmas."""
    return int(aura["spread_px"]) + int(np.ceil(3 * aura["blur_px"]))


def derive_aura(rgba: np.ndarray, meta: dict, aura: dict) -> tuple[np.ndarray, dict]:
    """The enraged aura's mask of every frame: the frame's alpha, padded by the glow's reach, halved, dilated
    by half the spread (a disc) and blurred by half the blur (a Gaussian sigma), as white with that alpha, so the game
    only tints and pulses it; blurring every frame at run time would cost the frame budget. Returns the masks as a grid of
    frames, with that grid's frame box."""
    width, height, columns = meta["frame_width"], meta["frame_height"], meta["columns"]
    count = meta["frame_count"]
    pad = aura_pad(aura)
    half_w, half_h = (width + 2 * pad + 1) // AURA_SCALE, (height + 2 * pad + 1) // AURA_SCALE
    spread = max(1, int(round(aura["spread_px"] / AURA_SCALE)))
    sigma = aura["blur_px"] / AURA_SCALE
    disc = [(dx, dy) for dy in range(-spread, spread + 1) for dx in range(-spread, spread + 1) if dx * dx + dy * dy <= spread * spread]
    rows = (count + columns - 1) // columns
    grid = np.zeros((rows * half_h, columns * half_w, 4), dtype=np.uint8)
    for index in range(count):
        left, top = (index % columns) * width, (index // columns) * height
        alpha = np.zeros((height + 2 * pad, width + 2 * pad), dtype=np.uint8)
        alpha[pad:pad + height, pad:pad + width] = rgba[top:top + height, left:left + width, 3]
        small = np.asarray(Image.fromarray(alpha, "L").resize((half_w, half_h), Image.Resampling.BOX), dtype=np.uint8)
        padded = np.pad(small, spread)
        grown = np.zeros_like(small)
        for dx, dy in disc:
            np.maximum(grown, padded[spread + dy:spread + dy + half_h, spread + dx:spread + dx + half_w], out=grown)
        glow = np.asarray(Image.fromarray(grown, "L").filter(ImageFilter.GaussianBlur(sigma)), dtype=np.uint8)
        cell = np.zeros((half_h, half_w, 4), dtype=np.uint8)
        cell[..., :3] = 255
        cell[..., 3] = glow
        cell[glow == 0] = 0
        gx, gy = (index % columns) * half_w, (index // columns) * half_h
        grid[gy:gy + half_h, gx:gx + half_w] = cell
    return grid, {"frame_width": half_w, "frame_height": half_h, "frame_count": count, "columns": columns, "rows": rows,
                  "pad_px": pad}


def write_pages(folder: Path, prefix: str, frames: list[Frame], pages: list[tuple[int, int]], places: dict[int, "Placed"],
                source_sha256: str) -> tuple[list[Path], list[dict], list[list[int]]]:
    """Writes packed frames' pages as WebP; returns the files, the pages' entries and each frame's entry."""
    canvases = [np.zeros((h, w, 4), dtype=np.uint8) for w, h in pages]
    entries = []
    for frame in frames:
        if frame.pixels is None:
            entries.append([0, 0, 0, 0, 0, 0, 0])
            continue
        place = places[frame.index]
        h, w = frame.pixels.shape[:2]
        canvases[place.page][place.y:place.y + h, place.x:place.x + w] = frame.pixels
        entries.append([place.page, place.x, place.y, w, h, frame.x, frame.y])
    written, page_entries = [], []
    for index, canvas in enumerate(canvases):
        file = f"{prefix}_p{index}.webp"
        data = webp_bytes(canvas, source_sha256)
        if len(data) > MAX_FILE_BYTES:
            raise ArtError(f"{prefix}: page {index} is {len(data)} bytes, over the {MAX_FILE_BYTES}-byte limit")
        (folder / file).write_bytes(data)
        written.append(folder / file)
        page_entries.append({"file": file, "width": int(canvas.shape[1]), "height": int(canvas.shape[0])})
    return written, page_entries, entries


def trim_frames(rgba: np.ndarray, meta: dict) -> list[Frame]:
    """Cuts the grid into frames and trims each to its visible pixels plus a transparent margin."""
    width, height, columns = meta["frame_width"], meta["frame_height"], meta["columns"]
    frames = []
    for index in range(meta["frame_count"]):
        left, top = (index % columns) * width, (index // columns) * height
        cell = rgba[top:top + height, left:left + width]
        ys, xs = np.nonzero(cell[..., 3] > 0)
        if len(xs) == 0:
            frames.append(Frame(index, None, 0, 0))
            continue
        x0, y0 = max(0, int(xs.min()) - MARGIN), max(0, int(ys.min()) - MARGIN)
        x1, y1 = min(width, int(xs.max()) + 1 + MARGIN), min(height, int(ys.max()) + 1 + MARGIN)
        pixels = cell[y0:y1, x0:x1].copy()
        pixels[pixels[..., 3] == 0] = 0
        frames.append(Frame(index, pixels, x0, y0))
    return frames


def pack_frames(name: str, frames: list[Frame]) -> tuple[list[tuple[int, int]], dict[int, Placed]]:
    """Packs trimmed frames into pages in rows by height: returns each page's size and each frame's place."""
    shown = [frame for frame in frames if frame.pixels is not None]
    for frame in shown:
        h, w = frame.pixels.shape[:2]
        if w + 2 * GUTTER > MAX_PAGE or h + 2 * GUTTER > MAX_PAGE:
            raise ArtError(f"{name}: frame {frame.index + 1} is {w}x{h} trimmed, too large for a {MAX_PAGE} px page")
    area = sum((frame.pixels.shape[0] + GUTTER) * (frame.pixels.shape[1] + GUTTER) for frame in shown)
    widest = max((frame.pixels.shape[1] for frame in shown), default=0) + 2 * GUTTER
    target = min(MAX_PAGE, max(widest, int(np.ceil(np.sqrt(area) * 1.05))))
    target = -(-target // 4) * 4
    order = sorted(shown, key=lambda frame: (-frame.pixels.shape[0], frame.index))
    pages: list[tuple[int, int]] = []
    places: dict[int, Placed] = {}
    page, x, y, row, used_width = 0, GUTTER, GUTTER, 0, 0
    for frame in order:
        h, w = frame.pixels.shape[:2]
        if x + w + GUTTER > target:
            x, y, row = GUTTER, y + row + GUTTER, 0
        if y + h + GUTTER > MAX_PAGE:
            pages.append((used_width, y))
            page, x, y, row, used_width = page + 1, GUTTER, GUTTER, 0, 0
        places[frame.index] = Placed(page, x, y)
        x += w + GUTTER
        row = max(row, h)
        used_width = max(used_width, x)
    if shown:
        pages.append((used_width, y + row + GUTTER))
    pages = [(-(-w // 4) * 4, -(-h // 4) * 4) for w, h in pages]
    return pages, places


def xmp(source_sha256: str) -> bytes:
    """The XMP packet a page carries: what built it and its source's SHA-256 (WebP has no PNG Comment chunk)."""
    text = ("Baffleword art, AI-assisted. Trimmed and packed by tools/art-pipeline/build_sprites.py from source "
            f"sha256:{source_sha256}")
    return ('<x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">'
            '<rdf:Description rdf:about="" xmlns:dc="http://purl.org/dc/elements/1.1/"><dc:description>'
            f'<rdf:Alt><rdf:li xml:lang="x-default">{text}</rdf:li></rdf:Alt></dc:description></rdf:Description>'
            '</rdf:RDF></x:xmpmeta>').encode("utf-8")


def webp_bytes(rgba: np.ndarray, source_sha256: str) -> bytes:
    """Encodes a page as WebP the one way the pipeline does, so the same pixels give the same bytes."""
    buffer = io.BytesIO()
    Image.fromarray(rgba, "RGBA").save(buffer, format="WEBP", quality=WEBP_QUALITY, alpha_quality=WEBP_ALPHA_QUALITY,
                                       method=WEBP_METHOD, xmp=xmp(source_sha256))
    return buffer.getvalue()


def build_sheet(art: Path, sheet: dict, out: Path) -> list[Path]:
    """Builds one sheet's folder under out and returns the files written."""
    name = sheet["name"]
    meta, rgba, png_sha, json_sha = read_source(art, sheet)
    segments = sheet.get("segments")
    if segments is not None:
        if "segments" in meta:
            raise ArtError(f"{name}: the source names segments of its own; the manifest can't set them too")
        count = int(meta.get("frame_count", 0))
        for key, (_, last) in segments.items():
            if last > count:
                raise ArtError(f"{name}: the segment '{key}' ends at frame {last}, past the sheet's {count} frames")
    art_rgba = rgba
    if sheet.get("rim") is not None:
        rgba = add_rim(rgba, meta, sheet["rim"])
    frames = trim_frames(rgba, meta)
    kept = sheet.get("frames")
    if kept is not None:
        for number in kept:
            if number > len(frames):
                raise ArtError(f"{name}: frame {number} is past the sheet's {len(frames)} frames")
        frames = [Frame(index, frames[number - 1].pixels, frames[number - 1].x, frames[number - 1].y)
                  for index, number in enumerate(kept)]
    pages, places = pack_frames(name, frames)
    folder = Path(out) / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    written, page_entries, entries = write_pages(folder, name, frames, pages, places, png_sha)
    shipped = {key: value for key, value in meta.items() if key != "image"}
    shipped["atlas"] = {"pages": page_entries, "frames": entries}
    shipped["source_sha256"] = {"png": png_sha, "json": json_sha}
    shipped["pack"] = sheet.get("pack")
    if kept is not None:
        shipped["frame_count"] = len(kept)
        shipped["frames_from_source"] = kept
    if segments is not None:
        shipped["segments"] = segments
    aura = sheet.get("aura")
    if aura is not None:
        # The phase-2 glow drawn behind the sheet: its own pages beside the sheet's, its frames in the same order.
        grid, box = derive_aura(art_rgba, meta, aura)
        aura_frames = trim_frames(grid, box)
        if kept is not None:
            aura_frames = [Frame(index, aura_frames[number - 1].pixels, aura_frames[number - 1].x, aura_frames[number - 1].y)
                           for index, number in enumerate(kept)]
        aura_pages, aura_places = pack_frames(f"{name} aura", aura_frames)
        aura_written, aura_page_entries, aura_entries = write_pages(folder, f"{name}_aura", aura_frames, aura_pages, aura_places, png_sha)
        written += aura_written
        shipped["aura"] = {**aura, "pad_px": box["pad_px"], "scale": AURA_SCALE, "frame_width": box["frame_width"],
                           "frame_height": box["frame_height"], "atlas": {"pages": aura_page_entries, "frames": aura_entries}}
    if "layer" in sheet:
        shipped.pop("layer", None)
        if sheet["layer"] is not None:
            shipped["layer"] = sheet["layer"]
    text = json.dumps(shipped, indent=2, ensure_ascii=False) + "\n"
    (folder / f"{name}.json").write_bytes(text.encode("utf-8"))
    written.append(folder / f"{name}.json")
    return written


def build(manifest: Path, art: Path, out: Path) -> list[Path]:
    """Builds every sheet the manifest lists."""
    written = []
    for sheet in read_manifest(manifest):
        written += build_sheet(art, sheet, out)
    return written


def check(manifest: Path, art: Path, out: Path) -> list[str]:
    """Rebuilds every sheet into a temporary folder and lists every difference from out."""
    differences = []
    with tempfile.TemporaryDirectory(prefix="baffleword-sprites-") as temporary:
        build(manifest, art, Path(temporary))
        for sheet in read_manifest(manifest):
            built, shipped = Path(temporary) / sheet["name"], Path(out) / sheet["name"]
            if not shipped.is_dir():
                differences.append(f"{sheet['name']}: not shipped in {out}")
                continue
            expected = sorted(path.name for path in built.iterdir())
            actual = sorted(path.name for path in shipped.iterdir())
            if expected != actual:
                differences.append(f"{sheet['name']}: ships {actual}, but the manifest builds {expected}")
                continue
            for file in expected:
                if not filecmp.cmp(built / file, shipped / file, shallow=False):
                    differences.append(f"{sheet['name']}/{file}: differs from what the manifest builds "
                                       f"(shipped sha256 {sha256_file(shipped / file)})")
    return differences


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("manifest", type=Path, help="the sprite manifest")
    parser.add_argument("--art", type=Path, required=True, help="the art library's root")
    parser.add_argument("--out", type=Path, default=SPRITES_DIR, help="the shipped sprites folder")
    parser.add_argument("--check", action="store_true", help="compare the shipped sheets with a fresh build")
    args = parser.parse_args(argv)
    below_normal()
    try:
        if args.check:
            differences = check(args.manifest, args.art, args.out)
            for line in differences:
                print(f"DIFFERS: {line}")
            names = [sheet["name"] for sheet in read_manifest(args.manifest)]
            if differences:
                print(f"FAIL: {len(differences)} differences in {len(names)} sheets")
                return 1
            print(f"OK: {len(names)} sheets are exactly what {args.manifest.name} builds: {', '.join(names)}")
            return 0
        written = build(args.manifest, args.art, args.out)
        for path in written:
            print(f"wrote {path.relative_to(args.out)} ({path.stat().st_size} bytes)")
        return 0
    except ArtError as error:
        print(f"ERROR: {error}")
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
