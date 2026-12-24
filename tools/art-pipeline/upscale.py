# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Upscale a scene to its 3:2 master with Real-ESRGAN (realesrgan-ncnn-vulkan), then write the shipped sizes.

Usage:
  python -I tools/art-pipeline/upscale.py SCENE --master MASTER.png [--master-size 3840x2560]
                                         [--ship OUT.png ...] [--ship-size 1536x1024 ...]
                                         [--gpu auto|N] [--tile N] [--report REPORT.json]

The scene (normally ChatGPT's 1536 x 1024) must be 3:2 within 1.5%, as the game requires of a master. The portable
realesrgan-ncnn-vulkan program enlarges it 4x on the GPU, through Vulkan, with the realesrgan-x4plus model, so no
Python ML stack is needed. The result is resized (LANCZOS) to the master size, 3840 x 2560 by default, and the master
to each shipped size: give --ship once per file and --ship-size once per file in the same order (1536 x 1024 when
there is no --ship-size, the size the placeholders use today).

realesrgan-ncnn-vulkan has no CPU mode (its main.cpp refuses any device that isn't a Vulkan GPU). Without a Vulkan
device it stops with "invalid gpu device", and this script says so plainly; `vulkaninfo --summary` lists the devices
a machine has. The program, its models and their SHA-256 pins come from art-pipeline.lock.json through
fetch_tools.py, and every pinned file is checked before each run.

BLOCKED: the license of the Real-ESRGAN model weights is unconfirmed, so the lock entry isn't approved and this
script stops before downloading anything. See README.md, 'Owner decision: upscaler weights'.
"""

from __future__ import annotations

import argparse
import json
import platform
import re
import subprocess
import sys
import tempfile
import time
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
import PIL                                              # noqa: E402
from PIL import Image                                   # noqa: E402

import fetch_tools                                      # noqa: E402
from art_common import (MASTER_ASPECT, MASTER_ASPECT_TOLERANCE, ArtError, art_comment, load_image,  # noqa: E402
                        outside_looks, resize_rgb8, rgb_array, write_png)

ENGINE = "realesrgan-ncnn-vulkan"
DEFAULT_MASTER = (3840, 2560)
DEFAULT_SHIP = (1536, 1024)
ENGINE_TIMEOUT_SECONDS = 1800
# ncnn prints one line per Vulkan device it opens, for example "[0 Intel(R) Iris(R) Xe Graphics]  queueC=1[1] ...".
DEVICE_LINE = re.compile(r"^\[(\d+) (.+?)\]\s+queueC=", re.M)
NO_DEVICE = ("invalid gpu device", "vkCreateInstance failed", "vkEnumeratePhysicalDevices failed")


class NoVulkanDevice(ArtError):
    """The machine has no Vulkan device for realesrgan-ncnn-vulkan, which has no CPU mode."""


@dataclass
class EngineRun:
    seconds: float
    devices: list[str] = field(default_factory=list)
    log: str = ""


def parse_devices(log: str) -> list[str]:
    """The Vulkan devices ncnn opened, as 'index: name'."""
    seen: dict[str, str] = {}
    for index, name in DEVICE_LINE.findall(log):
        seen.setdefault(index, name.strip())
    return [f"{index}: {name}" for index, name in seen.items()]


def no_device_message() -> str:
    return ("no Vulkan device: realesrgan-ncnn-vulkan runs on a Vulkan GPU only and has no CPU mode. Install or "
            "update the GPU driver (vulkaninfo --summary lists the devices), or run this step on a machine with a "
            "Vulkan GPU.")


def engine_command(exe: Path, models: Path, model: str, scale: int, source: Path, target: Path, gpu: str,
                   tile: int) -> list[str]:
    command = [str(exe), "-i", str(source), "-o", str(target), "-n", model, "-s", str(scale), "-m", str(models),
               "-t", str(tile), "-f", "png"]
    if gpu != "auto":
        command += ["-g", gpu]
    return command


def run_engine(command: list[str]) -> EngineRun:
    started = time.perf_counter()
    try:
        done = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace",
                              timeout=ENGINE_TIMEOUT_SECONDS)
    except FileNotFoundError as error:
        raise ArtError(f"cannot start {command[0]}: {error}") from error
    run = EngineRun(time.perf_counter() - started, [], (done.stdout + done.stderr).strip())
    run.devices = parse_devices(run.log)
    if any(marker in run.log for marker in NO_DEVICE) or (done.returncode != 0 and not run.devices):
        raise NoVulkanDevice(no_device_message() + (f"\nThe program said: {run.log[-600:]}" if run.log else ""))
    if done.returncode != 0:
        raise ArtError(f"{ENGINE} failed with exit code {done.returncode}: {run.log[-1200:]}")
    return run


def check_master_shape(width: int, height: int, what: str) -> None:
    if abs(width / height - MASTER_ASPECT) > MASTER_ASPECT_TOLERANCE:
        raise ArtError(f"{what} is {width} x {height}; a scene master is 3:2 (within 1.5%). Crop it to 3:2 first.")


def write_sizes(enlarged: Image.Image, source_sha256: str, master: Path, master_size: tuple[int, int],
                ships: list[tuple[Path, tuple[int, int]]]) -> dict[str, object]:
    """Resizes the engine's output to the master, and the master to every shipped size; returns what was written."""
    check_master_shape(*master_size, "--master-size")
    started = time.perf_counter()
    master_image = resize_rgb8(enlarged, master_size)
    written = {"master": {"path": str(master.resolve()), "size": list(master_size),
                          "sha256": write_png(master_image, master, art_comment(source_sha256, "Upscaled master"))}}
    for path, size in ships:
        check_master_shape(*size, f"the ship size {size[0]} x {size[1]}")
        image = resize_rgb8(master_image, size)
        written.setdefault("ship", []).append({"path": str(path.resolve()), "size": list(size), "sha256": write_png(
            image, path, art_comment(source_sha256, f"Scene at {size[0]}x{size[1]} from the upscaled master"))})
    written["resize seconds"] = round(time.perf_counter() - started, 3)
    return written


def engine_files(entry: fetch_tools.Download) -> tuple[Path, Path, str, int]:
    folder = fetch_tools.ensure_extracted(entry)
    engine = entry.engine
    return (folder / str(engine["exe"]), folder / str(engine["models"]), str(engine["model"]),
            int(engine["scale"]))


def parse_size(text: str) -> tuple[int, int]:
    try:
        width, height = (int(v) for v in text.lower().split("x"))
    except ValueError:
        raise ArtError(f"'{text}' is not a size; write WIDTHxHEIGHT, for example 1536x1024") from None
    return width, height


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("scene", help="the scene to upscale (PNG, JPEG or WebP, 3:2)")
    parser.add_argument("--master", required=True, help="the master PNG to write")
    parser.add_argument("--master-size", default=f"{DEFAULT_MASTER[0]}x{DEFAULT_MASTER[1]}",
                        help=f"the master's size (default {DEFAULT_MASTER[0]}x{DEFAULT_MASTER[1]})")
    parser.add_argument("--ship", action="append", default=[], help="a shipped-size PNG to write (repeatable)")
    parser.add_argument("--ship-size", action="append", default=[],
                        help=f"the size of each --ship file, in order (default {DEFAULT_SHIP[0]}x{DEFAULT_SHIP[1]})")
    parser.add_argument("--gpu", default="auto", help="the Vulkan device index, or auto")
    parser.add_argument("--tile", type=int, default=0, help="tile size for the GPU (0 picks one from its memory)")
    parser.add_argument("--report", help="write the run's details and timings as JSON (outside any look folder)")
    args = parser.parse_args(argv)
    try:
        total = time.perf_counter()
        sizes = [parse_size(s) for s in args.ship_size] or [DEFAULT_SHIP] * len(args.ship)
        if len(sizes) != len(args.ship):
            raise ArtError("give one --ship-size per --ship, in the same order (or none for 1536x1024)")
        scene = load_image(Path(args.scene))
        check_master_shape(scene.image.width, scene.image.height, args.scene)
        rgb_array(scene.image, args.scene)
        entry = fetch_tools.find(ENGINE)
        if not entry.approved:
            raise ArtError(f"{ENGINE} is blocked, so nothing was downloaded or run. {entry.blocked}")
        exe, models, model, scale = engine_files(entry)
        with tempfile.TemporaryDirectory(prefix="baffleword-upscale-") as temp:
            source, target = Path(temp) / "in.png", Path(temp) / "out.png"
            scene.image.convert("RGB").save(source, format="PNG")
            run = run_engine(engine_command(exe, models, model, scale, source, target, args.gpu, args.tile))
            enlarged = load_image(target, formats=("PNG",)).image.convert("RGB")
        expected = (scene.image.width * scale, scene.image.height * scale)
        if enlarged.size != expected:
            raise ArtError(f"{ENGINE} wrote {enlarged.width} x {enlarged.height}; expected {expected[0]} x {expected[1]}")
        written = write_sizes(enlarged, scene.sha256, Path(args.master), parse_size(args.master_size),
                              list(zip((Path(p) for p in args.ship), sizes)))
        resize_seconds = written.pop("resize seconds")
        report = {
            "tool": "tools/art-pipeline/upscale.py",
            "scene": {"path": str(Path(args.scene).resolve()), "sha256": scene.sha256,
                      "size": [scene.image.width, scene.image.height]},
            "engine": {"name": ENGINE, "version": entry.version, "archive sha256": entry.sha256, "model": model,
                       "scale": scale, "device": "Vulkan GPU", "devices": run.devices, "gpu": args.gpu,
                       "tile": args.tile},
            **written,
            "timings (s)": {"engine": round(run.seconds, 3), "resize": resize_seconds,
                            "total": round(time.perf_counter() - total, 3)},
            "versions": {"python": platform.python_version(), "numpy": np.__version__, "pillow": PIL.__version__},
        }
        if args.report:
            outside_looks(Path(args.report), "--report").write_text(json.dumps(report, indent=2) + "\n",
                                                                    encoding="utf-8", newline="\n")
        print(f"master: {args.master} ({written['master']['size'][0]} x {written['master']['size'][1]})")
        for ship in written.get("ship", []):
            print(f"ship: {ship['path']} ({ship['size'][0]} x {ship['size'][1]})")
        print(f"engine on {', '.join(run.devices) or 'an unnamed Vulkan device'}: {run.seconds:.2f} s; "
              f"total {report['timings (s)']['total']:.2f} s")
        return 0
    except (ArtError, fetch_tools.FetchError) as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
