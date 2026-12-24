# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Prepare the expanded tile, weather and equipment icons from their original transparent sheets."""

import json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from build_visitors import ASSETS, HERE, ROOT, cut_cells, digest, portrait


SIZE = 192

# The faces of a traced die and of a die a hint lights: the same sky blue and pale gold as every other board's, each with
# a bright ring just inside the world's frame. The frame itself stays as it was painted, warmed or cooled at its rim.
STATES = {
    "selected": {"face": (190, 232, 255), "ring": (0, 176, 255), "rim": (40, 196, 255), "rim_amount": .62},
    "lit": {"face": (255, 250, 228), "ring": (255, 176, 0), "rim": (255, 214, 64), "rim_amount": .72},
}


def gold_center(pixels):
    """Returns how much of each pixel is the plain gold center that holds the letter, from 0 to 1."""
    middle = pixels[80:112, 80:112, :3].reshape(-1, 3).astype(float)
    distance = np.linalg.norm(pixels[:, :, :3].astype(float) - np.median(middle, axis=0), axis=2)
    close = Image.fromarray(((distance < 62) * 255).astype("uint8")).copy()
    ImageDraw.floodfill(close, (SIZE // 2, SIZE // 2), 128)
    center = Image.fromarray(((np.array(close) == 128) * 255).astype("uint8"))
    # Closing fills the grain's pinholes, and the blur gives the edge back its antialiasing.
    center = center.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(.8))
    return np.array(center).astype(float) / 255


def sparkles(center):
    """Returns a layer with a four-pointed star in each corner of the center, as on every other board's lit tile."""
    rows, columns = np.where(center > .5)
    left, right, top, bottom = columns.min(), columns.max(), rows.min(), rows.max()
    scale = 4
    layer = Image.new("RGBA", (SIZE * scale, SIZE * scale))
    pen = ImageDraw.Draw(layer)
    inset, reach, waist = 23, 9, 2.4
    for x in (left + inset, right - inset):
        for y in (top + inset, bottom - inset):
            points = [(0, -reach), (waist, -waist), (reach, 0), (waist, waist), (0, reach), (-waist, waist), (-reach, 0), (-waist, -waist)]
            outline = [((x + dx) * scale, (y + dy) * scale) for dx, dy in points]
            pen.polygon(outline, fill=(255, 255, 240, 255))
            pen.line([*outline, outline[0]], fill=(214, 128, 0, 255), width=5, joint="curve")
    return layer.resize((SIZE, SIZE), Image.Resampling.LANCZOS)


def mastery_state(face, state):
    """Returns the traced or the lit die drawn from the world's gold one."""
    look = STATES[state]
    color = face[:, :, :3].astype(float)
    center = gold_center(face)
    grain = color.mean(axis=2) / np.median(color[center > .9].mean(axis=1))
    x, y = np.meshgrid(np.arange(SIZE), np.arange(SIZE))
    depth = np.minimum(np.minimum(x, SIZE - 1 - x), np.minimum(y, SIZE - 1 - y))
    rim = (np.clip(1 - depth / 16, 0, 1) * look["rim_amount"])[:, :, None]
    color = color * (1 - rim) + np.array(look["rim"]) * rim
    painted = np.clip(np.array(look["face"]) * (1 + ((grain - 1) * .45))[:, :, None], 0, 255)
    solid = Image.fromarray((center * 255).astype("uint8"))
    core = np.array(solid.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(1.1))).astype(float) / 255
    glow = np.array(solid.filter(ImageFilter.MinFilter(13)).filter(ImageFilter.GaussianBlur(5))).astype(float) / 255
    painted = painted * glow[:, :, None] + np.array(look["ring"]) * (1 - glow)[:, :, None]
    painted = painted * core[:, :, None] + np.array(look["ring"]) * (1 - core)[:, :, None]
    color = color * (1 - center[:, :, None]) + painted * center[:, :, None]
    result = Image.fromarray(np.dstack([np.clip(color, 0, 255).astype("uint8"), face[:, :, 3]]), "RGBA")
    return Image.alpha_composite(result, sparkles(center)) if state == "lit" else result


def mastery_face(image, look):
    face = np.array(image.resize((SIZE, SIZE), Image.Resampling.LANCZOS).convert("RGBA"))
    destination = ASSETS / "Looks" / look / "frames"
    Image.fromarray(face).save(destination / "mastery-normal.png")
    for state in STATES:
        mastery_state(face, state).save(destination / ("mastery-" + state + ".png"))


def main():
    folder = HERE / "collection"
    catalog = json.loads((ROOT / "src/Baffleword.Core/Arcade/arcade.json").read_text(encoding="utf-8"))
    looks = {world["id"]: world["lookId"] for world in catalog["worlds"]}
    for entry in json.loads((folder / "sources.json").read_text(encoding="utf-8")):
        source = folder / entry["file"]
        if digest(source) != entry["sha256"]:
            raise ValueError(f"Source changed: {source}")
        with Image.open(source) as sheet:
            cells = cut_cells(sheet, len(entry["rows"]), entry["columns"])
        for row, names in enumerate(entry["rows"]):
            for col, name in enumerate(names):
                image = cells[row, col]
                if min(image.size) < 48:
                    raise ValueError(f"Incomplete source cell: {name}")
                if entry["id"] == "mastery":
                    mastery_face(image, looks[name])
                else:
                    portrait(image, ASSETS / "Arcade/Icons" / ("extra_" + name.replace("-", "_") + ".png"))


if __name__ == "__main__":
    main()
