# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Fit a raw generated frame to a look's 9-slice frame piece, or grade a fitted frame into its dark variant.

Usage:
  python -I tools/art-pipeline/fit_frame.py RAW --piece NAME --out OUT.png [--look LOOK] [--key auto|#RRGGBB]
                                            [--opaque] [--alpha-floor N] [--strict]
  python -I tools/art-pipeline/fit_frame.py RAW --size WxH --insets L,T,R,B --out OUT.png [...]
  python -I tools/art-pipeline/fit_frame.py --dark-from LIGHT.png --out DARK.png [--grade NAME] [--grades FILE]

Fitting:
  1. Checks the image (magic bytes, full decode) and its background. Real transparency, or a faint near-transparent
     haze, is trimmed to the art's alpha bounding box. A painted checkerboard is refused. A flat background color
     is refused unless --key keys it out (--key auto takes the color from the border). An image opaque to its edges
     is refused unless --opaque says it really is a solid rectangle. A body whose alpha sits on one level from 240
     to 254 (image generators write 253) is lifted to opaque.
  2. Resamples the art to the piece's exact size (LANCZOS on premultiplied alpha in 32-bit float, so edges get no
     dark fringes). The corners keep their shape. When the art is wider or taller than the piece, only the middle
     bands take up the difference, as the game stretches them anyway.
  3. Checks the 9-slice regions. A corner or edge the art doesn't reach is an error. Detail along a stretched edge
     or center, or a seam in a tiled one, is a warning (--strict makes warnings errors).
  4. Writes an 8-bit RGBA PNG at the piece's size (the look system's 2x art). Nothing is written when there is an
     error.
A state's art (pressed, focus) can be fitted from its normal art's box instead of its own (build_look.py's
"cropLike"), so a state that sits on the same canvas lines up with the normal art and the swap doesn't jump.

The piece's size, insets and fills come from a look (default: the tabletop look in the repository): its look.json
and the size of the piece's current image. --size and --insets fit a piece without a look. --dark-from grades a
fitted light frame with a preset from grades.json (default 'lamplight': lower exposure, warmer highlights, deeper
shadows); alpha is left as it is.
"""

from __future__ import annotations

import argparse
import sys
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
from PIL import Image                                   # noqa: E402

from art_common import (ALPHA_FLOOR, DEFAULT_LOOK, ArtError, FitPlan, FrameCheck, FramePiece, Prepared,  # noqa: E402
                        Source, apply_grade, art_comment, check_frame, find_grade, fit_nine_slice, frame_pieces,
                        load_image, plan_fit, prepare_art, rgba_array, to_rgba8, write_png)

# Mention a shape difference above this share (the middle bands absorb it).
SHAPE_NOTE = 0.02
DEFAULT_GRADE = "lamplight"


@dataclass
class FitResult:
    rgba8: np.ndarray
    source: Source
    prepared: Prepared
    plan: FitPlan
    check: FrameCheck
    notes: list[str] = field(default_factory=list)

    def report(self, piece: FramePiece) -> list[str]:
        x0, y0, x1, y1 = self.prepared.bbox
        width, height = piece.size
        lines = [
            f"raw: {self.source.path} ({self.source.image.width} x {self.source.image.height}, "
            f"sha256 {self.source.sha256})",
            f"background: {self.prepared.background.describe()}",
            f"art: x {x0}..{x1}, y {y0}..{y1} ({x1 - x0} x {y1 - y0})",
            f"fit: {piece.slot} {width} x {height}, insets {list(piece.insets)}; corners scaled "
            f"{self.plan.scale:.4f}; middle bands at {self.plan.squeeze[0]:.0%} across and "
            f"{self.plan.squeeze[1]:.0%} down of the corners' scale",
        ]
        lines += [f"note: {note}" for note in self.notes]
        lines += [f"warning: {warning}" for warning in self.check.warnings]
        lines += [f"error: {error}" for error in self.check.errors]
        return lines


def plan_notes(plan: FitPlan) -> list[str]:
    notes = []
    if plan.scale > 1.0:
        notes.append(f"the art is smaller than the piece and was enlarged {plan.scale:.2f}x; generate it larger "
                     "for crisp edges")
    mismatch = plan.shape_mismatch
    if abs(mismatch) > SHAPE_NOTE:
        squeeze = plan.squeeze[0] if mismatch > 0 else plan.squeeze[1]
        notes.append(f"the art is {abs(mismatch):.0%} {'wider' if mismatch > 0 else 'taller'} than the piece; "
                     f"the corners keep their shape and the middle {'across' if mismatch > 0 else 'down'} is "
                     f"drawn at {squeeze:.0%} of their scale")
    return notes


def fit_piece(raw: Path, piece: FramePiece, key: str | None = None, opaque: bool = False,
              floor: float = ALPHA_FLOOR, crop: tuple[int, int, int, int] | None = None) -> FitResult:
    """Fits one raw generation to a frame piece and checks the result. With crop, the art is fitted from that box (a
    state's art from its normal art's box, so the two line up) instead of its own."""
    source = load_image(raw)
    prepared = prepare_art(rgba_array(source.image), key=key, opaque=opaque, floor=floor)
    if crop is not None:
        height, width = prepared.rgba.shape[:2]
        if crop[2] > width or crop[3] > height:
            raise ArtError(f"the crop box {list(crop)} doesn't fit in the {width} x {height} art; state art shares its "
                           "normal art's canvas")
        prepared = Prepared(prepared.rgba, crop, prepared.background,
                            prepared.notes + [f"fitted from its normal art's box {list(crop)}"])
    plan = plan_fit(prepared.bbox, piece.size, piece.insets)
    rgba8 = to_rgba8(fit_nine_slice(prepared.rgba, plan))
    check = check_frame(rgba8 / 255.0, piece.insets, piece.edges, piece.center)
    notes = list(source.warnings) + prepared.notes + plan_notes(plan)
    return FitResult(rgba8, source, prepared, plan, check, notes)


def grade_rgba8(rgba8: np.ndarray, grade_name: str, grades: Path | None = None) -> np.ndarray:
    return to_rgba8(apply_grade(rgba8 / 255.0, find_grade(grade_name, grades)))


def find_piece(look: Path, name: str) -> FramePiece:
    pieces = frame_pieces(look)
    if name not in pieces:
        raise ArtError(f"the look at {look} has no frame '{name}' (its frames: {', '.join(pieces)})")
    return pieces[name]


def parse_size(text: str) -> tuple[int, int]:
    try:
        width, height = (int(v) for v in text.lower().split("x"))
    except ValueError:
        raise ArtError(f"'{text}' is not a size; write WIDTHxHEIGHT, for example 192x96") from None
    if width < 1 or height < 1:
        raise ArtError(f"'{text}' is not a size")
    return width, height


def parse_insets(text: str) -> tuple[int, int, int, int]:
    try:
        values = tuple(int(v) for v in text.split(","))
    except ValueError:
        raise ArtError(f"'{text}' is not four insets; write LEFT,TOP,RIGHT,BOTTOM, for example 28,28,28,28") from None
    if len(values) != 4:
        raise ArtError(f"'{text}' is not four insets; write LEFT,TOP,RIGHT,BOTTOM")
    return values


def run_fit(args: argparse.Namespace) -> int:
    if args.size or args.insets:
        if not (args.size and args.insets):
            raise ArtError("--size and --insets go together")
        piece = FramePiece(args.piece or "frame", parse_size(args.size), parse_insets(args.insets), 2,
                           args.edges, args.center)
    elif args.piece:
        piece = find_piece(Path(args.look), args.piece)
    else:
        raise ArtError("name the piece (--piece NAME, read from --look) or give --size and --insets")
    floor = ALPHA_FLOOR if args.alpha_floor is None else args.alpha_floor / 255
    result = fit_piece(Path(args.raw), piece, key=args.key, opaque=args.opaque, floor=floor)
    for line in result.report(piece):
        print(line)
    if result.check.errors or (args.strict and result.check.warnings):
        print(f"not written: {len(result.check.errors)} error(s), {len(result.check.warnings)} warning(s)"
              f"{' (--strict)' if args.strict else ''}")
        return 1
    digest = write_png(Image.fromarray(result.rgba8), Path(args.out),
                       art_comment(result.source.sha256, f"Fitted to {piece.slot} {piece.size[0]}x{piece.size[1]}"))
    print(f"wrote {args.out} (sha256 {digest})")
    return 0


def run_dark(args: argparse.Namespace) -> int:
    source = load_image(Path(args.dark_from), formats=("PNG",))
    rgba8 = grade_rgba8(np.asarray(source.image.convert("RGBA")), args.grade, Path(args.grades) if args.grades else None)
    digest = write_png(Image.fromarray(rgba8), Path(args.out),
                       art_comment(source.sha256, f"Graded '{args.grade}'"))
    print(f"graded {args.dark_from} with '{args.grade}' -> {args.out} (sha256 {digest})")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("raw", nargs="?", help="the raw generated frame (PNG, JPEG or WebP)")
    parser.add_argument("--out", required=True, help="the PNG to write")
    parser.add_argument("--piece", help="the frame slot, for example buttonPrimary")
    parser.add_argument("--look", default=str(DEFAULT_LOOK), help="the look folder or look.json that sizes the piece")
    parser.add_argument("--size", help="the piece's size, WIDTHxHEIGHT (instead of reading it from a look)")
    parser.add_argument("--insets", help="the piece's 9-slice insets, LEFT,TOP,RIGHT,BOTTOM (with --size)")
    parser.add_argument("--edges", default="stretch", choices=("stretch", "tile"), help="edge fill (with --size)")
    parser.add_argument("--center", default="stretch", choices=("stretch", "tile"), help="center fill (with --size)")
    parser.add_argument("--key", help="key out a flat background: 'auto' (the border color) or #RRGGBB")
    parser.add_argument("--opaque", action="store_true", help="accept art that is opaque to its edges, untrimmed")
    parser.add_argument("--alpha-floor", type=int, help="alpha (0-255) at or below which a pixel is background "
                        f"(default {round(ALPHA_FLOOR * 255)})")
    parser.add_argument("--strict", action="store_true", help="treat warnings as errors")
    parser.add_argument("--dark-from", help="grade this fitted light frame into its dark variant instead of fitting")
    parser.add_argument("--grade", default=DEFAULT_GRADE, help=f"grade preset (default {DEFAULT_GRADE})")
    parser.add_argument("--grades", help="the grades file (default tools/art-pipeline/grades.json)")
    args = parser.parse_args(argv)
    try:
        if args.dark_from:
            if args.raw:
                raise ArtError("--dark-from grades a fitted frame; give no raw image with it")
            return run_dark(args)
        if not args.raw:
            raise ArtError("give the raw image to fit, or --dark-from LIGHT.png")
        return run_fit(args)
    except ArtError as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
