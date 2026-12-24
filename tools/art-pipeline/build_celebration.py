# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Builds the celebration set (the medallion, its glow, the ribbons, the rosettes and the confetti sheet) for the
results' award card and trophy stage, from a manifest that pins each of UI-6's picks by SHA-256.

  <venv python> -I build_celebration.py MANIFEST [--out FOLDER] [--check]

Each piece is cleaned as the UI-6 README asks: alpha 240 and up made opaque and below 16 cleared (the glow keeps its
soft alpha, cleared only below 4), then cropped to its visible box and resampled (premultiplied, so no dark fringes):
- the medallion and its glow to their "width";
- each ribbon to its "width", with its end caps (their measured share of the visible width, plus 2 px) written as the
  3-slice insets;
- each rosette to its "height";
- the confetti sheet cut into its grid's cells and rebuilt with every cell at "cell" pixels, each cell on its own.

The folder gets the PNGs (each naming its source's SHA-256 in its comment) and celebration.json, which the game reads.
--check builds into a temporary folder and compares it with --out byte for byte.
"""

from __future__ import annotations

import argparse
import filecmp
import json
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

from art_common import (  # noqa: E402
    REPO, ArtError, alpha_bbox, art_comment, clean_sprite_alpha, load_image, resize_rgba, rgba_array, sprite_bbox,
    to_rgba8, write_png)

CELEBRATION_DIR = REPO / "src" / "Baffleword.App" / "Assets" / "Celebration"
# The glow is mostly soft alpha: it keeps it, cleared only below this (UI-6 README, "What the pipeline must do").
GLOW_FLOOR = 4 / 255
# Each ribbon cap's inset takes this margin past its measured edge.
CAP_MARGIN = 2
COLOURWAYS = ("crimson", "gold")


def load_manifest(path: Path) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    if data.get("schema") != 1:
        raise ArtError(f"{path}: \"schema\" must be 1")
    expected = {"medallion", "medallionGlow", "confetti", *(f"ribbon-{c}" for c in COLOURWAYS),
                *(f"rosette-{c}" for c in COLOURWAYS)}
    pieces = data.get("pieces", {})
    missing = sorted(expected - set(pieces))
    extra = sorted(set(pieces) - expected)
    if missing or extra:
        raise ArtError(f"{path}: the pieces are {sorted(expected)}; missing {missing}, unknown {extra}")
    return data


def open_piece(manifest: Path, data: dict, name: str):
    entry = data["pieces"][name]
    source = load_image((manifest.parent / data["sources"] / entry["source"]).resolve(), ("PNG",))
    if entry.get("sha256") != source.sha256:
        raise ArtError(f"{name}: {source.path} has SHA-256 {source.sha256}; the manifest pins {entry.get('sha256')}")
    return entry, source


def scaled(size: tuple[int, int], width: int | None = None, height: int | None = None) -> tuple[int, int]:
    w, h = size
    if width is not None:
        return width, max(1, round(h * width / w))
    return max(1, round(w * height / h)), height


def sprite(rgba: np.ndarray, glow: bool) -> tuple[np.ndarray, tuple[int, int, int, int]]:
    """A piece's cleaned pixels and visible box."""
    if glow:
        out = rgba.copy()
        out[..., 3] = np.where(out[..., 3] < GLOW_FLOOR - 1e-9, 0.0, out[..., 3])
        out[out[..., 3] == 0.0, :3] = 0.0
        return out, alpha_bbox(out[..., 3], GLOW_FLOOR - 0.5 / 255)
    out = clean_sprite_alpha(rgba)
    return out, sprite_bbox(out)


def build(manifest: Path, folder: Path) -> dict:
    data = load_manifest(manifest)
    folder.mkdir(parents=True)
    shipped: dict[str, object] = {"schema": 1}
    records = []

    def write(name: str, pixels: np.ndarray, sha256: str, operation: str) -> str:
        digest = write_png(Image.fromarray(to_rgba8(pixels)), folder / name, art_comment(sha256, operation))
        records.append({"file": name, "sha256": digest, "operation": operation, "source sha256": sha256})
        return name

    for name, file in (("medallion", "medallion.png"), ("medallionGlow", "medallion-glow.png")):
        entry, source = open_piece(manifest, data, name)
        pixels, (x0, y0, x1, y1) = sprite(rgba_array(source.image), glow=name == "medallionGlow")
        size = scaled((x1 - x0, y1 - y0), width=entry["width"])
        shipped[name] = write(file, resize_rgba(pixels[y0:y1, x0:x1], size), source.sha256,
                              f"Cropped to its visible box and resampled to {size[0]}x{size[1]}")

    ribbons = {}
    for colourway in COLOURWAYS:
        entry, source = open_piece(manifest, data, f"ribbon-{colourway}")
        pixels, (x0, y0, x1, y1) = sprite(rgba_array(source.image), glow=False)
        size = scaled((x1 - x0, y1 - y0), width=entry["width"])
        left, right = (round(fraction * size[0]) + CAP_MARGIN for fraction in entry["caps"])
        if left + right >= size[0]:
            raise ArtError(f"ribbon-{colourway}: its caps ({left} + {right} px) leave no middle at {size[0]} px")
        image = write(f"ribbon-{colourway}.png", resize_rgba(pixels[y0:y1, x0:x1], size), source.sha256,
                      f"3-slice ribbon resampled to {size[0]}x{size[1]}, end caps {left} and {right} px")
        ribbons[colourway] = {"image": image, "insets": [left, right]}
    shipped["ribbons"] = ribbons

    rosettes = {}
    for colourway in COLOURWAYS:
        entry, source = open_piece(manifest, data, f"rosette-{colourway}")
        pixels, (x0, y0, x1, y1) = sprite(rgba_array(source.image), glow=False)
        size = scaled((x1 - x0, y1 - y0), height=entry["height"])
        rosettes[colourway] = write(f"rosette-{colourway}.png", resize_rgba(pixels[y0:y1, x0:x1], size), source.sha256,
                                    f"Cropped to its visible box and resampled to {size[0]}x{size[1]}")
    shipped["rosettes"] = rosettes

    entry, source = open_piece(manifest, data, "confetti")
    rgba = clean_sprite_alpha(rgba_array(source.image))
    columns, rows, cell = entry["columns"], entry["rows"], entry["cell"]
    height, width = rgba.shape[:2]
    xs = [column * width // columns for column in range(columns + 1)]
    ys = [row * height // rows for row in range(rows + 1)]
    sheet = np.zeros((rows * cell, columns * cell, 4))
    for row in range(rows):
        for column in range(columns):
            piece = rgba[ys[row]:ys[row + 1], xs[column]:xs[column + 1]]
            if not (piece[..., 3] > 0).any():
                raise ArtError(f"confetti: frame {row * columns + column + 1} is empty")
            sheet[row * cell:(row + 1) * cell, column * cell:(column + 1) * cell] = resize_rgba(piece, (cell, cell))
    shipped["confetti"] = {"image": write("confetti.png", sheet, source.sha256,
                                          f"Confetti sheet {columns}x{rows} at {cell} px a frame"),
                           "columns": columns, "rows": rows}

    (folder / "celebration.json").write_text(json.dumps(shipped, indent=2) + "\n", encoding="utf-8", newline="\n")
    return {"tool": "tools/art-pipeline/build_celebration.py", "aiAssisted": True, "files": records}


def compare(shipped: Path, fresh: Path) -> list[str]:
    def listing(root: Path) -> set[str]:
        return {p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file()} if root.is_dir() else set()
    have, want = listing(shipped), listing(fresh)
    return ([f"{name}: in {shipped} but not built from the manifest" for name in sorted(have - want)]
            + [f"{name}: built from the manifest but missing from {shipped}" for name in sorted(want - have)]
            + [f"{name}: differs from what the manifest builds" for name in sorted(have & want)
               if not filecmp.cmp(shipped / name, fresh / name, shallow=False)])


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("manifest")
    parser.add_argument("--out", default=str(CELEBRATION_DIR))
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args(argv)
    manifest, out = Path(args.manifest).resolve(), Path(args.out).resolve()
    try:
        with tempfile.TemporaryDirectory(prefix="baffleword-celebration-") as temp:
            fresh = Path(temp) / "celebration"
            record = build(manifest, fresh)
            if args.check:
                differences = compare(out, fresh)
                for line in differences:
                    print(line)
                print(f"{len(record['files']) + 1} files built from {manifest.name}; {len(differences)} differ from {out}")
                return 1 if differences else 0
            out.mkdir(parents=True, exist_ok=True)
            for path in out.glob("*"):
                if path.is_file():
                    path.unlink()
            for path in fresh.glob("*"):
                (out / path.name).write_bytes(path.read_bytes())
    except ArtError as error:
        print(f"error: {error}")
        return 1
    print(f"built {len(record['files']) + 1} files into {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
