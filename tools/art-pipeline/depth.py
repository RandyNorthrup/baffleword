# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Make a scene's depth map with Depth Anything V2 Small (Apache-2.0), run by onnxruntime on the CPU.

Usage (in the pipeline's environment, see below):
  python -I tools/art-pipeline/depth.py SCENE --out DEPTH.png [--size 768x512] [--raw-out RAW.png]
                                       [--percentiles 1 99] [--blur 3] [--threads N] [--report REPORT.json]

The scene (PNG, JPEG or WebP; the upscaled master or ChatGPT's 1536 x 1024) is prepared the way the model expects
(its preprocessor_config.json): keeping its shape, the side that changes least goes to 518 px and both sides round
to multiples of 14 (bicubic), then the ImageNet mean and deviation are taken out. The model returns relative inverse
depth, so larger is nearer. That map is normalized between two percentiles (1 and 99 by default, so a few stray
pixels can't flatten the rest), resized to the depth size (bicubic), rounded to 8-bit grayscale and softened with a
Gaussian blur. Near is white, far is black, and mid-grey stays still, which is the game's convention: the drift
shader in src/Baffleword.Fx/Scenes/SceneRenderer.cs reads the red channel, moves white with the drift and black
against it. The defaults match the placeholder depth maps (768 x 512, blur 3), which is half the 1536 x 1024 scene.

--raw-out also writes the normalized map at the model's own resolution as an unblurred 16-bit PNG, so
build_look.py can make any depth size from it later.

onnxruntime runs from the pipeline's own environment. Run `python -I tools/art-pipeline/fetch_tools.py setup` once,
then run this script with %LOCALAPPDATA%\\baffleword-tools\\venv\\Scripts\\python.exe. The model file is pinned by
SHA-256 in art-pipeline.lock.json and checked on every run. Only the Small model is used: Depth Anything V2 Base,
Large and Giant are CC BY-NC 4.0.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import platform
import sys
import time
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
import PIL                                              # noqa: E402
from PIL import Image, ImageFilter                      # noqa: E402

import fetch_tools                                      # noqa: E402
from art_common import (ArtError, art_comment, load_image, outside_looks, resize_grey, to_unit8,  # noqa: E402
                        write_png)

MODEL = "depth-anything-v2-small"
INPUT_SIZE = 518
MULTIPLE = 14
MEAN = np.array([0.485, 0.456, 0.406], dtype=np.float32)
STD = np.array([0.229, 0.224, 0.225], dtype=np.float32)
DEFAULT_SIZE = (768, 512)
DEFAULT_PERCENTILES = (1.0, 99.0)
DEFAULT_BLUR = 3.0
VENV_HINT = ("run `python -I tools/art-pipeline/fetch_tools.py setup` once, then run this script with "
             "%LOCALAPPDATA%\\baffleword-tools\\venv\\Scripts\\python.exe -I")


def constrain(value: float, multiple: int = MULTIPLE) -> int:
    """Rounds to a multiple, as the model's preprocessor does (Python rounding), never below one multiple."""
    return max(multiple, int(round(value / multiple) * multiple))


def model_input_size(width: int, height: int, input_size: int = INPUT_SIZE) -> tuple[int, int]:
    """The model input size for an image (DPTImageProcessor with keep_aspect_ratio and ensure_multiple_of=14)."""
    scale_width, scale_height = input_size / width, input_size / height
    if abs(1 - scale_width) < abs(1 - scale_height):
        scale_height = scale_width
    else:
        scale_width = scale_height
    return constrain(scale_width * width), constrain(scale_height * height)


def preprocess(image: Image.Image, input_size: int = INPUT_SIZE) -> np.ndarray:
    """The model's input: 1 x 3 x H x W float32, resized bicubically and normalized with the ImageNet statistics."""
    rgb = image.convert("RGB")
    resized = rgb.resize(model_input_size(*rgb.size, input_size), Image.Resampling.BICUBIC)
    values = (np.asarray(resized, dtype=np.float32) / 255.0 - MEAN) / STD
    return np.ascontiguousarray(values.transpose(2, 0, 1)[None])


def normalise(prediction: np.ndarray, percentiles: tuple[float, float]) -> tuple[np.ndarray, float, float]:
    """Inverse depth to 0..1 between two percentiles, near = 1."""
    low, high = (float(v) for v in np.percentile(prediction, percentiles))
    if not math.isfinite(low) or not math.isfinite(high) or high - low < 1e-6:
        raise ArtError("the depth estimate is flat: the model sees no depth in this scene")
    return np.clip((prediction.astype(np.float64) - low) / (high - low), 0.0, 1.0), low, high


def ship_map(normalised: np.ndarray, size: tuple[int, int], blur: float) -> Image.Image:
    """The depth map the game reads: 8-bit grayscale at the depth size, softened."""
    image = Image.fromarray(to_unit8(resize_grey(normalised, size)))
    return image.filter(ImageFilter.GaussianBlur(blur)) if blur > 0 else image


def raw_map(normalised: np.ndarray) -> Image.Image:
    return Image.fromarray(np.round(normalised * 65535.0).astype(np.uint16))


def open_session(model: Path, threads: int):
    try:
        import onnxruntime
    except ImportError:
        raise ArtError(f"onnxruntime is not installed in this Python ({sys.executable}); {VENV_HINT}") from None
    options = onnxruntime.SessionOptions()
    options.intra_op_num_threads = threads
    options.inter_op_num_threads = 1
    options.use_deterministic_compute = True
    session = onnxruntime.InferenceSession(str(model), sess_options=options, providers=["CPUExecutionProvider"])
    return onnxruntime, session


def estimate(scene: Image.Image, model: Path, threads: int, input_size: int = INPUT_SIZE) -> tuple[np.ndarray, dict]:
    """Runs the model on a scene; returns the raw inverse depth (H x W) and timings and run details."""
    timings = {}
    started = time.perf_counter()
    onnxruntime, session = open_session(model, threads)
    timings["load model"] = time.perf_counter() - started
    started = time.perf_counter()
    batch = preprocess(scene, input_size)
    timings["preprocess"] = time.perf_counter() - started
    started = time.perf_counter()
    (prediction,) = session.run([session.get_outputs()[0].name], {session.get_inputs()[0].name: batch})
    timings["inference"] = time.perf_counter() - started
    details = {"onnxruntime": onnxruntime.__version__, "providers": session.get_providers(), "threads": threads,
               "device": "CPU (onnxruntime CPUExecutionProvider)", "model input": [batch.shape[3], batch.shape[2]]}
    return prediction[0], {"timings": timings, **details}


def parse_size(text: str) -> tuple[int, int]:
    try:
        width, height = (int(v) for v in text.lower().split("x"))
    except ValueError:
        raise ArtError(f"'{text}' is not a size; write WIDTHxHEIGHT, for example 768x512") from None
    return width, height


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("scene", help="the scene image (PNG, JPEG or WebP)")
    parser.add_argument("--out", required=True, help="the 8-bit depth map to write (PNG)")
    parser.add_argument("--size", default=f"{DEFAULT_SIZE[0]}x{DEFAULT_SIZE[1]}",
                        help=f"the depth map size (default {DEFAULT_SIZE[0]}x{DEFAULT_SIZE[1]}, the look's depth size)")
    parser.add_argument("--raw-out", help="also write the normalized map at the model's resolution, 16-bit, unblurred")
    parser.add_argument("--percentiles", nargs=2, type=float, default=DEFAULT_PERCENTILES, metavar=("LOW", "HIGH"),
                        help="normalize between these percentiles of the estimate (default 1 99)")
    parser.add_argument("--blur", type=float, default=DEFAULT_BLUR, help="Gaussian blur radius in depth-map pixels")
    parser.add_argument("--input-size", type=int, default=INPUT_SIZE, help="the model's input size (default 518)")
    parser.add_argument("--threads", type=int, default=min(8, os.cpu_count() or 1), help="CPU threads")
    parser.add_argument("--report", help="write the run's details and timings as JSON (outside any look folder)")
    args = parser.parse_args(argv)
    try:
        total = time.perf_counter()
        size = parse_size(args.size)
        low_pct, high_pct = args.percentiles
        if not 0 <= low_pct < high_pct <= 100:
            raise ArtError("--percentiles needs LOW < HIGH, both from 0 to 100")
        scene = load_image(Path(args.scene))
        aspect = scene.image.width / scene.image.height
        if abs(size[0] / size[1] - aspect) > 0.02 * aspect:
            raise ArtError(f"a {size[0]} x {size[1]} depth map doesn't match the {scene.image.width} x "
                           f"{scene.image.height} scene's shape (the game allows 2%)")
        started = time.perf_counter()
        entry = fetch_tools.find(MODEL)
        model = fetch_tools.ensure(entry)
        verify_seconds = time.perf_counter() - started
        prediction, run = estimate(scene.image, model, args.threads, args.input_size)
        started = time.perf_counter()
        normalised, low, high = normalise(prediction, (low_pct, high_pct))
        image = ship_map(normalised, size, args.blur)
        digest = write_png(image, Path(args.out), art_comment(scene.sha256, f"Depth map ({MODEL})"))
        raw_digest = None
        if args.raw_out:
            raw_digest = write_png(raw_map(normalised), Path(args.raw_out),
                                   art_comment(scene.sha256, f"Normalized depth ({MODEL}, 16-bit)"))
        run["timings"]["postprocess and write"] = time.perf_counter() - started
        run["timings"]["verify model file"] = verify_seconds
        run["timings"]["total"] = time.perf_counter() - total
        report = {
            "tool": "tools/art-pipeline/depth.py",
            "scene": {"path": str(Path(args.scene).resolve()), "sha256": scene.sha256,
                      "size": [scene.image.width, scene.image.height]},
            "model": {"name": MODEL, "version": entry.version, "sha256": entry.sha256, "license": entry.license},
            **{k: v for k, v in run.items() if k != "timings"},
            "estimate range": [round(float(prediction.min()), 4), round(float(prediction.max()), 4)],
            "normalized between": {"percentiles": [low_pct, high_pct], "values": [round(low, 4), round(high, 4)]},
            "out": {"path": str(Path(args.out).resolve()), "sha256": digest, "size": list(size), "blur": args.blur},
            "raw out": {"path": str(Path(args.raw_out).resolve()), "sha256": raw_digest,
                        "size": [prediction.shape[1], prediction.shape[0]]} if args.raw_out else None,
            "timings (s)": {k: round(v, 3) for k, v in run["timings"].items()},
            "versions": {"python": platform.python_version(), "numpy": np.__version__, "pillow": PIL.__version__},
        }
        if args.report:
            outside_looks(Path(args.report), "--report").write_text(json.dumps(report, indent=2) + "\n",
                                                                    encoding="utf-8", newline="\n")
        print(f"depth: {args.out} ({size[0]} x {size[1]}, sha256 {digest})")
        print(f"model input {run['model input'][0]} x {run['model input'][1]} on {run['device']}, "
              f"{args.threads} threads")
        print("timings: " + ", ".join(f"{k} {v:.2f} s" for k, v in run["timings"].items()))
        return 0
    except (ArtError, fetch_tools.FetchError) as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
