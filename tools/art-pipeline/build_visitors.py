# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Prepare the first-release visitor artwork from the recorded originals and the owner's wave-two sheets."""

import argparse
import hashlib
import json
import shutil
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

import build_sprites


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ASSETS = ROOT / "src/Baffleword.App/Assets"
FRAMES = 320
PORTRAITS = {
    "dragon": "dragon_idle_loop", "mole": "mole_pop_up_steal", "spider": "spider_idle_loop",
    "sloth": "sloth_crawl_loop", "panther": "panther_pounce", "ufo": "alien_ufo_idle_loop",
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")


def cut_cells(image, rows, columns=3):
    """Keep full connected silhouettes even when a wing extends across the nominal cell boundary."""
    rgba = np.array(image.convert("RGBA"))
    height, width = rgba.shape[:2]
    alpha = rgba[:, :, 3]
    count, labels, boxes, centers = cv2.connectedComponentsWithStats((alpha > 45).astype("uint8"))
    groups = {(r, c): [] for r in range(rows) for c in range(columns)}
    for i in range(1, count):
        if boxes[i, 4] < 4:
            continue
        x, y = centers[i]
        groups[min(rows - 1, int(y * rows / height)), min(columns - 1, int(x * columns / width))].append(i)
    result = {}
    for key, parts in groups.items():
        if not parts:
            continue
        mask = np.isin(labels, parts)
        fringe = cv2.dilate(mask.astype("uint8"), np.ones((7, 7), dtype="uint8")) > 0
        mask |= fringe & (alpha <= 45)
        part = rgba.copy()
        part[~mask, 3] = 0
        sprite = Image.fromarray(part)
        result[key] = sprite.crop(sprite.getbbox())
    return result


def portrait(image, destination):
    bounds = image.getchannel("A").getbbox()
    if not bounds:
        raise ValueError(f"Empty portrait for {destination.stem}")
    body = image.crop(bounds)
    body.thumbnail((148, 148), Image.Resampling.LANCZOS)
    icon = Image.new("RGBA", (160, 160))
    icon.alpha_composite(body, ((160 - body.width) // 2, (160 - body.height) // 2))
    icon.save(destination)


def generated_sources(stage, icons):
    inputs = []
    for source in json.loads((HERE / "visitors/sources.json").read_text(encoding="utf-8")):
        path = HERE / "visitors" / source["file"]
        if digest(path) != source["sha256"]:
            raise ValueError(f"Unrecognized artwork: {path}")
        with Image.open(path) as image:
            cells = cut_cells(image, len(source["rows"]))
        for row, creature in enumerate(source["rows"]):
            if creature is None:
                continue
            name = "visit_" + creature.replace("-", "_")
            poses = [cells[row, col] for col in range(3)]
            largest = max(max(pose.size) for pose in poses)
            scale = (FRAMES - 20) / largest
            strip = Image.new("RGBA", (FRAMES * 3, FRAMES))
            for col, pose in enumerate(poses):
                pose = pose.resize((max(1, round(pose.width * scale)), max(1, round(pose.height * scale))), Image.Resampling.LANCZOS)
                strip.alpha_composite(pose, (col * FRAMES + (FRAMES - pose.width) // 2, (FRAMES - pose.height) // 2))
            folder = stage / name
            folder.mkdir()
            strip.save(folder / (name + "_sheet.png"))
            write_json(folder / (name + ".json"), {
                "name": name, "image": name + "_sheet.png", "frame_width": FRAMES, "frame_height": FRAMES,
                "frame_count": 3, "columns": 3, "rows": 1, "order": "row-major", "fps": 4, "loop": False,
                "anchor": {"x": FRAMES // 2, "y": FRAMES // 2, "kind": "body_center"}, "tile_size_px": 192,
            })
            portrait(poses[0], icons / (name + ".png"))
            inputs.append((stage, entry(folder, name, name, "visitor-" + creature)))
    return inputs


def entry(folder, name, relative, pack):
    return {"name": name, "source": relative, "png": {"sha256": digest(folder / (name + "_sheet.png"))},
            "json": {"sha256": digest(folder / (name + ".json"))}, "scale": 1, "pack": pack}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--art", type=Path, required=True)
    args = parser.parse_args()
    icons = ASSETS / "Arcade/Icons"
    with tempfile.TemporaryDirectory(prefix="baffleword-visitor-art-") as temporary:
        stage = Path(temporary)
        packed = stage / "packed"
        packed.mkdir()
        sources = generated_sources(stage, icons)
        pinned = json.loads((HERE / "visitors/wave-two.json").read_text(encoding="utf-8"))
        for item in pinned:
            art = args.art / item["source"]
            for role in ("png", "json"):
                file = art / (item["name"] + ("_sheet.png" if role == "png" else ".json"))
                if digest(file) != item[role]["sha256"]:
                    raise ValueError(f"Source changed: {file}")
            if item["name"] in PORTRAITS.values():
                creature = next(key for key, value in PORTRAITS.items() if value == item["name"])
                meta = json.loads((art / (item["name"] + ".json")).read_text(encoding="utf-8"))
                with Image.open(art / (item["name"] + "_sheet.png")) as sprite:
                    frame = meta["frame_count"] // 2
                    x, y = frame % meta["columns"] * meta["frame_width"], frame // meta["columns"] * meta["frame_height"]
                    portrait(sprite.convert("RGBA").crop((x, y, x + meta["frame_width"], y + meta["frame_height"])), icons / ("visit_" + creature + ".png"))
            if not item.get("reuse"):
                sources.append((args.art, item))
        for art, sheet in sources:
            build_sprites.build_sheet(art, sheet, packed)
            name = sheet["name"]
            shutil.copytree(packed / name, ASSETS / "Sprites" / name, dirs_exist_ok=True)
        print(f"Prepared {len(sources)} visitor sheets and {len(list(icons.glob('visit_*.png')))} portraits.")


if __name__ == "__main__":
    main()
