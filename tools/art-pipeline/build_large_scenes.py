# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build high-resolution backgrounds from the paintings named by the shipped looks.

Pass the path to AMD FidelityFX CLI v1.0.3. The approved base paintings remain the
source for every build. Run this tool after replacing any painting.
"""

import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile

from PIL import Image


LOOKS = Path(__file__).resolve().parents[2] / "src/Baffleword.App/Assets/Looks"
LOCK = Path(__file__).with_name("art-pipeline.lock.json")


def scenes():
    originals = set()
    for manifest in LOOKS.glob("*/look.json"):
        scene = json.loads(manifest.read_text(encoding="utf-8"))["scene"]
        for room in (scene, *scene.get("rooms", {}).values()):
            originals.update(manifest.parent / path for path in room["image"].values())
    return sorted(originals)


def build(cli, source, work):
    destination = source.parent / "large" / source.with_suffix(".jpg").name
    enlarged, sharpened = work / "enlarged.png", work / "sharpened.png"
    for options, original, output in (
        (["-Mode", "EASU", "-Scale", "2x", "2x"], source, enlarged),
        (["-Mode", "RCAS", "-Sharpness", "1.2"], enlarged, sharpened),
    ):
        subprocess.run([cli, *options, original, output], check=True, stdout=subprocess.DEVNULL)
    destination.parent.mkdir(exist_ok=True)
    with Image.open(source) as base, Image.open(sharpened) as master:
        if master.size != (base.width * 2, base.height * 2):
            raise ValueError(f"Unexpected master dimensions for {source}")
        temporary = destination.with_suffix(".tmp")
        master.convert("RGB").save(temporary, "JPEG", quality=90, optimize=True, subsampling=0)
        temporary.replace(destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cli", type=Path)
    args = parser.parse_args()
    downloads = json.loads(LOCK.read_text(encoding="utf-8"))["downloads"]
    tool = next(item for item in downloads if item["name"] == "fidelityfx-cli")
    if hashlib.sha256(args.cli.read_bytes()).hexdigest() != tool["files"]["FidelityFX_CLI.exe"]:
        parser.error("Use the official FidelityFX CLI v1.0.3 Windows executable.")
    originals = scenes()
    with tempfile.TemporaryDirectory(prefix="baffleword-scenes-") as folder:
        for source in originals:
            build(args.cli.resolve(), source, Path(folder))
    print(f"Built {len(originals)} high-resolution scenes.")


if __name__ == "__main__":
    main()
