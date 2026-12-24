# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Compress the game's fonts to WOFF2 for the website. The fonts themselves stay as they are, as their license asks.

Usage: python site/tools/build_font.py
Needs fonttools and brotli.
"""

from pathlib import Path

from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[2]
FONTS = ("LilitaOne-Regular", "Nunito-Medium", "Nunito-Bold")


def main():
    for name in FONTS:
        font = TTFont(ROOT / f"src/Baffleword.App/Assets/Fonts/{name}.ttf", recalcBBoxes=False, recalcTimestamp=False)
        font.flavor = "woff2"
        target = ROOT / f"site/public/fonts/{name}.woff2"
        font.save(target)
        print(f"{target.name}: {target.stat().st_size / 1000:.0f} kB")


if __name__ == "__main__":
    main()
