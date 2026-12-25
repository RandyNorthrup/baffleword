# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Cuts the Windows installer's two pictures out of the game's own art.

  <venv python> -I build_installer_art.py [--check]

build/windows/side.png is the title scene around the dragon, under the logo. The wizard shows it at 164:314, and at
534 x 1022 on a screen set to 250%, which is the size it's drawn at. build/windows/icon.png is the app's icon.
--check compares the pictures with the shipped ones.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from PIL import Image, ImageChops

REPO = Path(__file__).resolve().parents[2]
LOOK = REPO / "src/Baffleword.App/Assets/Looks/tabletop"
OUT = REPO / "build/windows"
SIDE = (534, 1022)
ICON = (160, 160)
# The left edge of the cut in the 3344-pixel scene: the dragon's face, wing and claw, and the tile it points at.
DRAGON_LEFT = 1210
LOGO_WIDTH = 486
LOGO_TOP = 30


def side() -> Image.Image:
    scene = Image.open(LOOK / "scene/large/lodge-dark.jpg").convert("RGB")
    width = round(scene.height * SIDE[0] / SIDE[1])
    picture = scene.crop((DRAGON_LEFT, 0, DRAGON_LEFT + width, scene.height)).resize(SIDE, Image.Resampling.LANCZOS)
    logo = Image.open(LOOK / "title/logo-dark.png").convert("RGBA")
    logo = logo.crop(logo.getchannel("A").getbbox())
    logo = logo.resize((LOGO_WIDTH, round(logo.height * LOGO_WIDTH / logo.width)), Image.Resampling.LANCZOS)
    picture.paste(logo, ((SIDE[0] - LOGO_WIDTH) // 2, LOGO_TOP), logo)
    return picture


def icon() -> Image.Image:
    return Image.open(REPO / "docs/assets/app-icon.png").convert("RGBA").resize(ICON, Image.Resampling.LANCZOS)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()
    for name, picture in (("side.png", side()), ("icon.png", icon())):
        path = OUT / name
        if not options.check:
            picture.save(path, optimize=True)
        elif ImageChops.difference(picture, Image.open(path).convert(picture.mode)).getbbox(alpha_only=False):
            sys.exit(f"{path} isn't what this script draws; run it without --check.")


if __name__ == "__main__":
    main()
