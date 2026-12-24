# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Make the website's pictures from the game's finished art and the screenshots in docs/assets.

Usage: python site/tools/build_images.py
Needs Pillow.
"""

from pathlib import Path

from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
LOOKS = ROOT / "src/Baffleword.App/Assets/Looks"
SHOTS = ROOT / "docs/assets"
OUT = ROOT / "site/public/img"
WORLDS = (
    "verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast", "shifting-sands", "clockwork-foundry",
    "arcane-library", "starfall-void", "neon-arcade", "emerald-jungle", "undersea-atlantis", "amusement-park",
)
PICTURES = ("game-standard", "arcade-boss", "arcade-hub", "math-sum-hunt", "play-hub", "round-results")


def save(image, name, quality=80):
    target = OUT / name
    target.parent.mkdir(parents=True, exist_ok=True)
    image.save(target, quality=quality, method=6)
    print(f"{name}: {image.width} x {image.height}, {target.stat().st_size / 1000:.0f} kB")


def fit(image, width):
    return image.resize((width, round(image.height * width / image.width)), Image.Resampling.LANCZOS)


def share_picture(scene, logo):
    """The picture that links to the site show: the title scene with the logo, 1200 x 630."""
    card = fit(scene, 1200)
    card = card.crop((0, 110, 1200, 740))
    sign = fit(logo, 560)
    shadow = Image.new("RGBA", card.size)
    shadow.paste((0, 0, 0, 190), (30, 60), sign.getchannel("A"))
    card = Image.alpha_composite(card.convert("RGBA"), shadow.filter(ImageFilter.GaussianBlur(16)))
    card.alpha_composite(sign, (24, 44))
    card.convert("RGB").save(OUT / "og.jpg", quality=86, optimize=True, progressive=True)


def main():
    scene = Image.open(LOOKS / "tabletop/scene/large/lodge-dark.jpg").convert("RGB")
    logo = Image.open(LOOKS / "tabletop/title/logo-dark.png").convert("RGBA")
    save(fit(scene, 2560), "hero.webp", 78)
    left = round(scene.width * 0.30)
    save(fit(scene.crop((left, 0, scene.width, scene.height)), 1080), "hero-small.webp", 76)
    save(fit(logo, 1120), "logo.webp", 86)
    share_picture(scene, logo)
    for world in WORLDS:
        art = next((LOOKS / world / "scene/large").glob("scene-*.jpg"))
        save(fit(Image.open(art).convert("RGB"), 640).crop((0, 0, 640, 427)), f"worlds/{world}.webp", 72)
    save(fit(Image.open(LOOKS / "amusement-park/scene/large/scene-dark.jpg").convert("RGB"), 1920), "arcade.webp", 66)
    for name in PICTURES:
        source = SHOTS / f"{name}.webp"
        shot = Image.open(source if source.exists() else source.with_suffix(".png")).convert("RGB")
        save(fit(shot, min(shot.width, 1600)), f"shots/{name}.webp", 82)


if __name__ == "__main__":
    main()
