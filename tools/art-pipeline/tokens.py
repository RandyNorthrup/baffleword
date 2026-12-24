# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Check a look's color tokens against the frame faces they are drawn on, and suggest colors that pass.

Usage:
  python -I tools/art-pipeline/tokens.py LOOK_DIR [LOOK_DIR ...] [--suggest]

Each text token is measured against every pixel of the faces the app draws it on: the opaque pixels of the frame's
9-slice center (inside its insets), in every variant the look has. A token passes on a face when 98% of those pixels
reach 4.5:1 (WCAG AA), the rule the game's readability gates apply to the pixels behind each text, so a stray glint
can't decide it but a real low-contrast patch does. A translucent token is composited over each pixel first. The tile
letters are measured on the tile faces the same way, each letter color must reach 4.5:1 against its own halo, the
heading's fills against the heading's outline, and the card text against the surfaces a look sets under it (Surface,
SurfaceMuted, AccentFaint: the Arcade's slot counts and key caps, the Cipher key).

With --suggest, every failing token gets the nearest color that passes on all of its faces: the token mixed towards
black or white by the smallest step that clears 4.5:1 with a little margin. The suggestions are a starting point;
the look's colors are chosen in its manifest. build_look.py runs the same check and refuses a look that fails it.

The faces each token is drawn on follow the app's styles (Themes/AppStyles.axaml): the card and the list panel carry
the card text, the panel and the plaque the felt text, and each button its own label.
"""

from __future__ import annotations

import argparse
import sys
from dataclasses import dataclass
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
from PIL import Image                                   # noqa: E402

from art_common import ArtError, look_folder, read_look_json, rgba_array, variant_paths  # noqa: E402

AA = 4.5
# The share of a face's pixels allowed below 4.5:1, as in the game's readability gates (TextContrast.cs).
TOLERANCE = 0.02
# A face pixel counts when it is this opaque (the scene shows through anything less).
OPAQUE = 0.98
# Suggestions aim this far above 4.5:1, so rounding and resampling can't tip them under.
SUGGEST_TARGET = 4.75

# The tokens drawn on each frame's face (the app's styles).
TEXT_ON_FRAMES: tuple[tuple[str, tuple[str, ...]], ...] = (
    ("card", ("TextStrong", "TextBody", "TextMuted", "Primary", "Success", "Error", "GoldText")),
    ("listPanel", ("TextStrong", "TextBody", "TextMuted", "Primary", "Success")),
    ("panel", ("OnPanel", "OnPanelMuted")),
    ("plaque", ("OnPanel",)),
    ("button", ("OnSecondary",)),
    ("iconButton", ("OnSecondary",)),
    ("buttonPrimary", ("OnPrimary",)),
    ("buttonDanger", ("OnDanger",)),
    ("tileNormal", ("TileText",)),
    ("tileLit", ("TileText",)),
    ("tileSelected", ("SelectedTileText",)),
)
# Pairs of tokens drawn on each other: a letter on its halo, the heading's fill on its outline, and the card text on
# the surfaces the app draws under it (the Arcade's slot counts and key caps on Surface, the Cipher key's letters on
# SurfaceMuted and, once revealed, on AccentFaint). A pair counts only when the look sets both tokens; a surface the
# look leaves to the app keeps the app's own color, which the app's gates check.
TOKEN_PAIRS: tuple[tuple[str, str], ...] = (
    ("TileText", "TileTextHalo"),
    ("SelectedTileText", "SelectedTileTextHalo"),
    ("HeadingFillTop", "HeadingOutline"),
    ("HeadingFillBottom", "HeadingOutline"),
    ("TextStrong", "Surface"),
    ("TextStrong", "SurfaceMuted"),
    ("TextMuted", "SurfaceMuted"),
    ("TextStrong", "AccentFaint"),
    ("TextMuted", "AccentFaint"),
)


def parse_color(text: str) -> np.ndarray:
    """#RRGGBB or #AARRGGBB as straight RGBA in 0..1."""
    digits = text.lstrip("#")
    if len(digits) == 6:
        digits = "FF" + digits
    if len(digits) != 8:
        raise ArtError(f"'{text}' is not a color; a color is #RRGGBB or #AARRGGBB")
    a, r, g, b = (int(digits[i:i + 2], 16) / 255.0 for i in range(0, 8, 2))
    return np.array([r, g, b, a])


def format_color(rgba: np.ndarray) -> str:
    r, g, b, a = (int(round(float(c) * 255)) for c in rgba)
    return f"#{r:02X}{g:02X}{b:02X}" if a == 255 else f"#{a:02X}{r:02X}{g:02X}{b:02X}"


def luminance(rgb: np.ndarray) -> np.ndarray:
    """WCAG relative luminance of sRGB colors in 0..1 (the last axis is r, g, b)."""
    linear = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    return linear @ np.array([0.2126, 0.7152, 0.0722])


def contrast(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    la, lb = luminance(a), luminance(b)
    return (np.maximum(la, lb) + 0.05) / (np.minimum(la, lb) + 0.05)


def ratios(token: np.ndarray, pixels: np.ndarray) -> np.ndarray:
    """The token's contrast against each pixel, the token composited over the pixel when translucent."""
    alpha = token[3]
    ink = token[:3] * alpha + pixels * (1 - alpha)
    return contrast(ink, pixels)


def face_pixels(folder: Path, frame: dict, variant: str, variants: list[str]) -> np.ndarray:
    """The opaque pixels of a frame's 9-slice center, as an N x 3 array."""
    relative = variant_paths(frame.get("image"), variants).get(variant)
    if relative is None:
        raise ArtError(f"{folder.name}: a frame has no {variant} image")
    with Image.open(folder / relative) as image:
        rgba = rgba_array(image)
    left, top, right, bottom = (int(v) for v in frame["insets"])
    height, width = rgba.shape[:2]
    centre = rgba[top:height - bottom, left:width - right].reshape(-1, 4)
    opaque = centre[centre[:, 3] >= OPAQUE, :3]
    if opaque.size == 0:
        raise ArtError(f"{folder.name}: the {variant} {relative} has no opaque face inside its insets")
    return opaque


@dataclass(frozen=True)
class Reading:
    """One token on one face: the share of the face's pixels at 4.5:1 or better, and the ratio at the 2nd percentile."""

    look: str
    variant: str
    token: str
    face: str
    color: str
    passing: float
    low: float

    @property
    def passes(self) -> bool:
        return self.passing >= 1 - TOLERANCE

    def __str__(self) -> str:
        verdict = "passes" if self.passes else "FAILS"
        return (f"{self.look} {self.variant}: {self.token} {self.color} on {self.face} {verdict}: "
                f"{self.passing:.1%} of the face at 4.5:1 or better, {self.low:.2f}:1 at the 2nd percentile")


def measure(token: str, color: np.ndarray, face: str, pixels: np.ndarray, look: str, variant: str) -> Reading:
    values = ratios(color, pixels)
    return Reading(look, variant, token, face, format_color(color), float((values >= AA).mean()),
                   float(np.percentile(values, 100 * TOLERANCE)))


def check_look(look: Path) -> tuple[list[Reading], dict[tuple[str, str], list[np.ndarray]]]:
    """Every reading of a look, and the faces each token of each variant is drawn on (for suggestions)."""
    folder = look_folder(look)
    data = read_look_json(folder)
    variants = list(data.get("variants") or [])
    frames = data.get("frames") or {}
    colors = data.get("colors") or {}
    readings: list[Reading] = []
    faces: dict[tuple[str, str], list[np.ndarray]] = {}
    for variant in variants:
        tokens = colors.get(variant) or {}
        for slot, names in TEXT_ON_FRAMES:
            if slot not in frames:
                continue
            pixels = face_pixels(folder, frames[slot], variant, variants)
            for name in names:
                if name in tokens:
                    readings.append(measure(name, parse_color(tokens[name]), slot, pixels, folder.name, variant))
                    faces.setdefault((variant, name), []).append(pixels)
        for text, behind in TOKEN_PAIRS:
            if text in tokens and behind in tokens:
                pixels = parse_color(tokens[behind])[None, :3]
                readings.append(measure(text, parse_color(tokens[text]), behind, pixels, folder.name, variant))
                faces.setdefault((variant, text), []).append(pixels)
    return readings, faces


def suggest(color: np.ndarray, faces: list[np.ndarray]) -> np.ndarray | None:
    """The token mixed towards black or white by the smallest step that passes on every face, or None."""
    best = None
    for target in (np.array([0.0, 0.0, 0.0]), np.array([1.0, 1.0, 1.0])):
        for step in range(1, 101):
            share = step / 100
            candidate = color.copy()
            candidate[:3] = color[:3] * (1 - share) + target * share
            candidate = np.round(candidate * 255) / 255
            if all(np.percentile(ratios(candidate, pixels), 100 * TOLERANCE) >= SUGGEST_TARGET for pixels in faces):
                if best is None or share < best[0]:
                    best = (share, candidate)
                break
    return None if best is None else best[1]


def token_problems(look: Path) -> list[str]:
    """Every failing reading of a look, as a sentence; empty when every token passes on every face."""
    readings, _ = check_look(look)
    return [str(reading) for reading in readings if not reading.passes]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("looks", nargs="+", help="look folders (or their look.json)")
    parser.add_argument("--suggest", action="store_true", help="suggest a passing color for each failing token")
    parser.add_argument("--all", action="store_true", help="print every reading, not only the failures")
    args = parser.parse_args(argv)
    failed = 0
    try:
        for look in args.looks:
            readings, faces = check_look(Path(look))
            failing = [r for r in readings if not r.passes]
            failed += len(failing)
            for reading in readings if args.all else failing:
                print(reading)
            if args.suggest:
                for variant, token in sorted({(r.variant, r.token) for r in failing}):
                    color = parse_color(next(r.color for r in failing if (r.variant, r.token) == (variant, token)))
                    better = suggest(color, faces[(variant, token)])
                    advice = format_color(better) if better is not None else "no mix of it with black or white passes"
                    print(f"suggest: {Path(look).name} {variant} {token} {format_color(color)} -> {advice}")
            lowest = min(readings, key=lambda r: r.low) if readings else None
            print(f"{Path(look).name}: {len(readings)} readings, {len(failing)} below 4.5:1"
                  + (f"; lowest {lowest.low:.2f}:1 ({lowest.token} on {lowest.face})" if lowest else ""))
    except ArtError as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
