# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Measure how far a frame's rim and corner ornaments reach in, so the text drawn on the frame keeps clear of them.

Usage:
  python -I tools/art-pipeline/padding.py LOOK_DIR [LOOK_DIR ...]

A 9-slice frame keeps its corners at their size and stretches or tiles its edges, so the content of a framed control
must stay clear of two things: the rim along each edge, and the ornaments in each corner that reach further in than the
rim. A pixel of the art is in the way when one of the text colors drawn on that frame (tokens.py) falls below 4.5:1 on
it, or when the art is not opaque there (the scene shows through). The padding is, for each side:

1. The rim's depth. Along each side, between the corners, the face starts at the first run of 4 px on screen with
   nothing in the way (a narrower gap between a rim's bands is part of the rim). Beyond that, a line along the side that
   is mostly in the way belongs to the rim too (an inner gold line), unless the face has lines like it (ruled paper):
   those, and the face's lines that cross the border, are the face's. The depth on a side is the 98th percentile over
   its length, the readability gates' tolerance, so a stray glint can't decide it.
2. Raised where a corner's ornament reaches past both rims (its pixels in the way that join the art's outline; specks
   on the face are the color check's business). The `padding` clears it across the frame, beside the content, unless
   clearing it downwards takes less than half the step, since most of the game's frames have more room across than
   down. The `narrowPadding`, for a frame drawn narrow (a rail beside the board), clears it downwards, unless clearing
   it across takes less than half the step, so the content keeps the frame's width.
3. Plus 2 px on screen, the ring around each letter the readability gates read, and never more than the inset.

The game keeps a framed control's content at least this far in (NineSliceFrame.ContentPadding), whatever padding the
control itself asks for. The normal art of every variant is measured and the largest padding kept. build_look.py
measures both for each frame whose manifest entry asks for `"padding": "measured"`; this script prints a built look's.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
from PIL import Image                                   # noqa: E402

from art_common import ArtError, look_folder, read_look_json, rgba_array, variant_paths  # noqa: E402
from tokens import AA, OPAQUE, TEXT_ON_FRAMES, parse_color, ratios  # noqa: E402

# The share of a side's columns allowed deeper than its rim depth, as in the readability gates (TextContrast.cs).
TOLERANCE = 0.02
# The face starts at the first run this long (on screen) with nothing in the way.
FACE_RUN = 4
# A line along a side's border: at least this share of its pixels in the way.
LINE = 0.5
# A line across the face (ruled paper, a stripe): at least this share of its pixels in the way.
FACE_LINE = 0.15
# Room for the ring around each letter that the readability gates read, on screen.
RING = 2
# A corner's pixels in the way that number this many or fewer (on screen, squared) are specks.
SPECK = 2
# The frames text is drawn on, and the tokens drawn on each (the icon button holds a centered icon, and tiles center
# their letters).
TEXT_FRAMES: dict[str, tuple[str, ...]] = {
    slot: names for slot, names in TEXT_ON_FRAMES if slot in
    ("card", "listPanel", "panel", "plaque", "button", "buttonPrimary", "buttonDanger")}


def in_the_way(rgba: np.ndarray, tokens: list[np.ndarray]) -> np.ndarray:
    """The pixels where a token falls below 4.5:1, or the art is not opaque; rgba is H x W x 4 in 0..1."""
    rgb = rgba[..., :3].reshape(-1, 3)
    blocked = np.zeros(rgb.shape[0], dtype=bool)
    for token in tokens:
        blocked |= ratios(token, rgb) < AA
    return blocked.reshape(rgba.shape[:2]) | (rgba[..., 3] < OPAQUE)


def joined_to_outline(blocked: np.ndarray) -> np.ndarray:
    """The pixels in the way that connect to the image's edge through pixels in the way (8-connected)."""
    joined = np.zeros_like(blocked)
    joined[0, :], joined[-1, :], joined[:, 0], joined[:, -1] = blocked[0, :], blocked[-1, :], blocked[:, 0], blocked[:, -1]
    while True:
        grown = joined.copy()
        grown[1:, :] |= joined[:-1, :]
        grown[:-1, :] |= joined[1:, :]
        grown[:, 1:] |= grown[:, :-1].copy()
        grown[:, :-1] |= grown[:, 1:].copy()
        grown &= blocked
        if np.array_equal(grown, joined):
            return joined
        joined = grown


def face_starts(strip: np.ndarray, run: int) -> np.ndarray:
    """Where the face starts in each column of a side's strip (depth x length, row 0 at the outer edge): at the first
    `run` rows in a row with nothing in the way, or at the strip's end."""
    rows, columns = strip.shape
    starts = np.full(columns, rows)
    clear_run = np.zeros(columns, dtype=int)
    found = np.zeros(columns, dtype=bool)
    for row in range(rows):
        clear_run = np.where(strip[row], 0, clear_run + 1)
        ends = (clear_run >= run) & ~found
        starts[ends] = row + 1 - run
        found |= ends
    # A clear run that reaches the strip's end goes on into the center.
    tail = ~found & (clear_run > 0)
    starts[tail] = rows - clear_run[tail]
    return starts


def side_depth(strip: np.ndarray, crossed: np.ndarray, parallel: float, run: int) -> tuple[int, np.ndarray]:
    """How deep a side's rim reaches, and which of its rows are the face's own lines.

    strip is the side's border, depth x length, row 0 at the outer edge. crossed marks the places along the edge where
    one of the face's lines (a ruled line, a stripe) crosses the border, which say nothing about the rim's depth.
    parallel is the largest share in the way of the face's lines parallel to this edge. Beyond where the face starts, a
    line along the edge is the rim's (an inner gold line), unless the face has lines parallel to it (ruled paper): then
    it is the face's. The depth is the 98th percentile over the places along the edge."""
    rows = strip.shape[0]
    kept = strip[:, ~crossed]
    if rows == 0 or kept.shape[1] == 0:
        return 0, np.zeros(rows, dtype=bool)
    lines = kept.mean(axis=1) >= LINE
    texture = lines & (parallel >= FACE_LINE)
    depths = face_starts(kept, run)
    for row in np.nonzero(lines & ~texture)[0]:
        depths = np.where(kept[row] & (depths <= row), row + 1, depths)
    return int(np.ceil(np.percentile(depths, 100 * (1 - TOLERANCE)))), texture


def measure(rgba: np.ndarray, insets: tuple[int, int, int, int], scale: int, tokens: list[np.ndarray],
            narrow: bool = False) -> list[int]:
    """One picture's padding in image pixels (left, top, right, bottom); with narrow, the corner ornaments are cleared
    downwards first."""
    blocked = in_the_way(rgba, tokens)
    height, width = blocked.shape
    left, top, right, bottom = insets
    run = FACE_RUN * scale
    centre = blocked[top:height - bottom, left:width - right]
    # The face's lines: rows (or columns) of the center with notably more in the way than its typical row (column), so
    # that ruled lines across the face don't read as a line down each column.
    rows_over = centre.mean(axis=1) - np.median(centre.mean(axis=1))
    columns_over = centre.mean(axis=0) - np.median(centre.mean(axis=0))
    ruled_rows, ruled_columns = rows_over >= FACE_LINE, columns_over >= FACE_LINE
    vertical, horizontal = float(columns_over.max()), float(rows_over.max())
    sides = [
        side_depth(blocked[top:height - bottom, :left].T, ruled_rows, vertical, run),
        side_depth(blocked[:top, left:width - right], ruled_columns, horizontal, run),
        side_depth(blocked[top:height - bottom, width - right:][:, ::-1].T, ruled_rows, vertical, run),
        side_depth(blocked[height - bottom:, left:width - right][::-1, :], ruled_columns, horizontal, run),
    ]
    pad = [depth for depth, _ in sides]
    texture = [lines for _, lines in sides]
    joined = joined_to_outline(blocked)
    speck = (SPECK * scale) ** 2
    # Each corner as (rows, columns) seen from its own outer corner, with the sides it touches (across, down); the
    # face's own lines through it don't count.
    corners = []
    for block, across, down in (
            (joined[:top, :left], 0, 1),
            (joined[:top, width - right:][:, ::-1], 2, 1),
            (joined[height - bottom:, :left][::-1, :], 0, 3),
            (joined[height - bottom:, width - right:][::-1, ::-1], 2, 3)):
        block = block & ~texture[down][:, None] & ~texture[across][None, :]
        corners.append((block, across, down))
    for _ in range(2):
        for corner, across, down in corners:
            ys, xs = np.nonzero(corner)
            reaching = (ys >= pad[down]) & (xs >= pad[across])
            if np.count_nonzero(reaching) <= speck:
                continue
            step_across = int(xs[reaching].max()) + 1 - pad[across]
            step_down = int(ys[reaching].max()) + 1 - pad[down]
            # Across first, unless down takes less than half the step; a narrow frame the other way round.
            clear_across = 2 * step_across < step_down if narrow else 2 * step_down >= step_across
            if clear_across:
                pad[across] += step_across
            else:
                pad[down] += step_down
    ring = RING * scale
    return [min(value + ring, inset) for value, inset in zip(pad, insets)]


def frame_padding(pictures: list[tuple[np.ndarray, list[np.ndarray]]], insets: tuple[int, int, int, int],
                  scale: int, narrow: bool = False) -> list[int]:
    """A frame's padding (or with narrow, its narrow padding): the largest on each side over its pictures, each
    (H x W x 4 in 0..1, the text colors of its variant drawn on it)."""
    measured = []
    for rgba, tokens in pictures:
        if not tokens:
            raise ArtError("no text color is drawn on it, so there is nothing to measure its rim against")
        measured.append(measure(rgba, insets, scale, tokens, narrow))
    return [max(values) for values in zip(*measured)]


def text_colors(colors: dict, slot: str) -> list[np.ndarray]:
    """The colors of one variant's tokens that are drawn on a frame."""
    return [parse_color(colors[name]) for name in TEXT_FRAMES[slot] if name in colors]


def look_padding(look: Path) -> dict[str, tuple[list[int], list[int]]]:
    """The measured padding and narrow padding of each text frame of a built look."""
    folder = look_folder(look)
    data = read_look_json(folder)
    variants = list(data.get("variants") or [])
    result = {}
    for slot in TEXT_FRAMES:
        frame = (data.get("frames") or {}).get(slot)
        if frame is None:
            continue
        pictures = []
        for variant, relative in variant_paths(frame.get("image"), variants).items():
            with Image.open(folder / relative) as image:
                pictures.append((rgba_array(image), text_colors((data.get("colors") or {}).get(variant) or {}, slot)))
        insets, scale = tuple(int(v) for v in frame["insets"]), int(frame.get("scale", 1))
        result[slot] = (frame_padding(pictures, insets, scale), frame_padding(pictures, insets, scale, narrow=True))
    return result


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("looks", nargs="+", help="look folders (or their look.json)")
    args = parser.parse_args(argv)
    try:
        for look in args.looks:
            data = read_look_json(look_folder(Path(look)))
            for slot, (padding, narrow) in look_padding(Path(look)).items():
                frame = data["frames"][slot]
                shipped = (frame.get("padding"), frame.get("narrowPadding"))
                note = "" if shipped == (None, None) else (
                    ", as shipped" if shipped == (padding, narrow) else f", shipped {shipped[0]} and {shipped[1]}")
                print(f"{Path(look).name} {slot}: {padding}, narrow {narrow}, of insets {frame['insets']} at "
                      f"{frame.get('scale', 1)}x{note}")
    except ArtError as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
