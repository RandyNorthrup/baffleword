# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build a complete look folder from a manifest, or check that a look folder is exactly what its manifest builds.

Usage:
  python -I tools/art-pipeline/build_look.py MANIFEST.json [--out LOOKS_DIR] [--report REPORT.json] [--strict]
  python -I tools/art-pipeline/build_look.py MANIFEST.json --check [--out LOOKS_DIR]
  python -I tools/art-pipeline/build_look.py --init-from LOOK_DIR MANIFEST.json

A manifest (JSON) maps every piece of a look to its source file and grade: the 16 frames and their state art, the
scene and its depth map per variant (and any room scenes, the trophy stage among them), the scene's layout and
thumbnail, the particle sheet and its emitters, the color tokens, the celebration settings, the look's metadata
and, for the menu look, the title (its logo, world props, stand-ins and creatures, laid out on the title scene). The
build:
  1. checks every source (magic bytes, full decode, and its SHA-256 when the manifest pins one);
  2. fits each frame the way fit_frame.py does (background check, trim, 9-slice resampling on premultiplied alpha),
     a state's art from its normal art's box where it says "cropLike": "image", spreads the end-to-end difference of
     each tiled piece of a frame marked "seamless" along the piece so it repeats without a seam, and derives a
     variant from another by a grade from grades.json;
  3. resizes each scene from its master to the shipped size (as PNG, or as JPEG when "scene.format" is "jpeg"), each
     depth map to the depth size, and the scene to its thumbnail's size;
  4. cuts the particle sheet into its grid's cells (alpha 240 and up made opaque, below 16 cleared) and rebuilds it
     with every cell at the cell size (128 px by default), each cell resampled on its own;
  5. cuts each title sprite from its source (alpha 240 and up made opaque, below 16 cleared, cropped to its alpha-16
     box) and resamples it to its box times the ship scale; a dark sprite is cut with its light art's box, or graded
     from the light sprite (optionally keeping its glowing pixels);
  6. writes look.json in the game's format 1, with "placeholder": false, and with each frame's padding and narrow
     padding: given in the manifest, or measured (padding.py) from the built art and the look's text colors where it
     says "measured";
  7. validates the result (the game's own checks, plus 8-bit RGBA frames, sprites and particle sheets, RGB scenes,
     grayscale depth maps and no empty frame corner or edge), and only then writes <out>/<id>: stale files there are
     removed and every built file is written. A color token below 4.5:1 on a frame face it is drawn on (tokens.py)
     is a warning, which --strict refuses.
--check builds into a temporary folder and compares every file byte for byte with <out>/<id>, so a shipped look is
known to come from its manifest. --init-from writes a manifest from an existing look (sizes, insets, fills, states,
layout, colors), with every source left empty to fill in.

The output is deterministic: the same sources, manifest, grades and pinned numpy and Pillow give the same bytes.
Reports go outside the Looks folder, because every JSON and PNG under it ships with the game.
"""

from __future__ import annotations

import argparse
import filecmp
import json
import platform
import re
import shutil
import sys
import tempfile
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
import PIL                                              # noqa: E402
from PIL import Image                                   # noqa: E402

from art_common import (ALPHA_FLOOR, DEPTH_ASPECT_TOLERANCE, JPEG_QUALITY, LOOKS_DIR, TITLE_EDGES,  # noqa: E402
                        ArtError, FramePiece, apply_grade, art_comment, check_frame, clean_sprite_alpha, cut_sprite,
                        find_grade, footprint_width, glow_mask, grade_interior, grey_array, image_header, load_image,
                        look_folder, look_format, outside_looks, read_look_json, resize_rgb8, resize_rgba, rgb_array,
                        rgba_array, seamless_tiles, sha256_file, sprite_bbox, to_rgba8, to_unit8, validate_look,
                        variant_paths, widescreen_title, write_jpeg, write_png)
from depth import ship_map                              # noqa: E402
from fit_frame import fit_piece, grade_rgba8            # noqa: E402
from padding import TEXT_FRAMES, frame_padding, text_colors  # noqa: E402
from tokens import token_problems                       # noqa: E402
from upscale import check_master_shape                  # noqa: E402

DEFAULT_GRADE = "lamplight"
_SHA256 = re.compile(r"[0-9a-f]{64}")
_KEY = re.compile(r"auto|#[0-9A-Fa-f]{6}")
FRAME_SOURCE_KEYS = {"source", "sha256", "grade", "key", "opaque", "alphaFloor", "interior"}
# State art may also be fitted from its normal art's box ("cropLike": "image"), so the swap doesn't jump.
STATE_SOURCE_KEYS = FRAME_SOURCE_KEYS | {"cropLike"}
SCENE_SOURCE_KEYS = {"source", "sha256", "grade"}
DEPTH_SOURCE_KEYS = {"source", "sha256", "blur"}
PARTICLE_SOURCE_KEYS = {"source", "sha256"}
SPRITE_SOURCE_KEYS = {"source", "sha256", "cropLike"}
SPRITE_DERIVED_KEYS = {"from", "grade", "keepGlow"}
SCENE_FORMATS = ("png", "jpeg")
# A title sprite's source box may differ from the layout's measured box by this many source pixels.
BBOX_TOLERANCE = 2
DEFAULT_SHIP_SCALE = 1.5
# A particle sheet's cells are rebuilt at this size by default (pixels a side).
DEFAULT_PARTICLE_CELL = 128
# A state fitted like its normal art may sit on a canvas this much larger or smaller (an edit can come back a pixel
# or two off); its normal art's box is scaled to it.
CANVAS_TOLERANCE = 0.02


# ----------------------------------------------------------------------------------------------------------------
# The manifest
# ----------------------------------------------------------------------------------------------------------------

class Manifest:
    """A look manifest: read, checked for shape, with its paths resolved."""

    def __init__(self, path: Path) -> None:
        self.path = Path(path).resolve()
        try:
            self.data = json.loads(self.path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError) as error:
            raise ArtError(f"cannot read the manifest {self.path}: {error}") from error
        self.problems: list[str] = []
        self.check()
        if self.problems:
            raise ArtError("the manifest has problems:\n  " + "\n  ".join(self.problems))
        self.base = (self.path.parent / self.data.get("sources", ".")).resolve()
        grades = self.data.get("grades")
        self.grades = (self.path.parent / grades).resolve() if grades else None

    @property
    def look(self) -> dict:
        return self.data["look"]

    @property
    def id(self) -> str:
        return self.look["id"]

    @property
    def variants(self) -> list[str]:
        return list(self.look["variants"])

    @property
    def scene(self) -> dict:
        return self.data["scene"]

    @property
    def frames(self) -> dict:
        return self.data["frames"]

    def source(self, entry: dict) -> Path:
        path = Path(entry["source"])
        return path if path.is_absolute() else self.base / path

    def problem(self, where: str, sentence: str) -> None:
        self.problems.append(f"{where}: {sentence}")

    def check(self) -> None:
        data = self.data
        if not isinstance(data, dict) or data.get("schema") != 1:
            self.problem("schema", "a manifest is a JSON object with \"schema\": 1")
            return
        look = data.get("look")
        if not isinstance(look, dict):
            self.problem("look", "missing; it holds id, name, kind, styles, defaultFor, variants and ambient")
            return
        for key in ("id", "name", "kind"):
            if not isinstance(look.get(key), str) or not look[key]:
                self.problem(f"look.{key}", "needs text")
        if ("ambient" in look) == ("particles" in data):
            self.problem("look.ambient", "a look names an ambient preset or has a \"particles\" sheet of its own, "
                                         "one or the other")
        elif "ambient" in look and (not isinstance(look["ambient"], str) or not look["ambient"]):
            self.problem("look.ambient", "needs text")
        if "season" in look and (not isinstance(look["season"], str) or not look["season"]):
            self.problem("look.season", "needs text: the season of a seasonal scape")
        variants = look.get("variants")
        if not isinstance(variants, list) or not variants or not all(v in look_format().variants for v in variants) \
                or len(set(variants)) != len(variants):
            self.problem("look.variants", f"needs a list of {' and/or '.join(look_format().variants)}")
            return
        for key in ("styles", "defaultFor"):
            if not isinstance(look.get(key, []), list):
                self.problem(f"look.{key}", "needs a list")
        scene = data.get("scene")
        if not isinstance(scene, dict):
            self.problem("scene", "missing")
        else:
            self.check_size(scene.get("size"), "scene.size")
            if scene.get("depthSize") is not None:
                self.check_size(scene["depthSize"], "scene.depthSize")
            if scene.get("format", "png") not in SCENE_FORMATS:
                self.problem("scene.format", f"is {' or '.join(SCENE_FORMATS)}")
            quality = scene.get("quality", JPEG_QUALITY)
            if not isinstance(quality, int) or isinstance(quality, bool) or not 50 <= quality <= 100:
                self.problem("scene.quality", "is a JPEG quality from 50 to 100")
            self.check_variants(scene.get("image"), "scene.image", SCENE_SOURCE_KEYS, grades=True)
            if "depth" in scene:
                self.check_variants(scene["depth"], "scene.depth", DEPTH_SOURCE_KEYS, grades=False)
            if "thumbnail" in scene:
                thumbnail = scene["thumbnail"]
                if not isinstance(thumbnail, dict) or set(thumbnail) != {"size"}:
                    self.problem("scene.thumbnail", "is {\"size\": [width, height]}: the picker's copy of the scene")
                else:
                    self.check_size(thumbnail["size"], "scene.thumbnail.size")
            rooms = scene.get("rooms", {})
            if not isinstance(rooms, dict):
                self.problem("scene.rooms", "needs an object of room names")
                rooms = {}
            for room, entry in rooms.items():
                where = f"scene.rooms.{room}"
                if room not in look_format().rooms:
                    self.problem(where, f"is not a room ({', '.join(look_format().rooms)})")
                elif not isinstance(entry, dict):
                    self.problem(where, "needs an object with image (and depth)")
                else:
                    self.check_variants(entry.get("image"), f"{where}.image", SCENE_SOURCE_KEYS, grades=True)
                    if "depth" in entry:
                        self.check_variants(entry["depth"], f"{where}.depth", DEPTH_SOURCE_KEYS, grades=False)
        frames = data.get("frames")
        if not isinstance(frames, dict):
            self.problem("frames", "missing")
        else:
            for slot in look_format().slots:
                if slot not in frames:
                    self.problem(f"frames.{slot}", "missing")
            for slot, frame in frames.items():
                self.check_frame(slot, frame)
        if not isinstance(data.get("colors"), dict):
            self.problem("colors", "missing: one object of color tokens per variant")
        if "title" in data:
            self.check_title(data["title"])
        if "particles" in data:
            self.check_particles(data["particles"])
        if "celebration" in data and not isinstance(data["celebration"], dict):
            self.problem("celebration", "is {\"colourway\": ..., \"glow\": ...}, written into look.json as it is")

    def check_particles(self, particles: object) -> None:
        if not isinstance(particles, dict):
            self.problem("particles", "needs an object with image, columns, rows and emitters")
            return
        self.check_variants(particles.get("image"), "particles.image", PARTICLE_SOURCE_KEYS, grades=False)
        for key in ("columns", "rows"):
            value = particles.get(key)
            if not isinstance(value, int) or isinstance(value, bool) or value < 1:
                self.problem(f"particles.{key}", "needs the sheet's grid as a whole number")
        cell = particles.get("cell", DEFAULT_PARTICLE_CELL)
        if not isinstance(cell, int) or isinstance(cell, bool) or not 16 <= cell <= 512:
            self.problem("particles.cell", "is the size of a rebuilt cell in pixels, from 16 to 512")
        if not isinstance(particles.get("emitters"), list) or not particles["emitters"]:
            self.problem("particles.emitters", "needs a list of emitters, written into look.json as they are")

    def check_title(self, title: object) -> None:
        if not isinstance(title, dict):
            self.problem("title", "needs an object with size, shadow, logo, spots and creatures")
            return
        self.check_size(title.get("size"), "title.size")
        self.check_scale(title, "title.shipScale")
        if not isinstance(title.get("shadow"), dict):
            self.problem("title.shadow", "needs a contact shadow per variant")
        if isinstance(title.get("logo"), dict):
            self.check_sprite(title["logo"], "title.logo", stands_on_table=False)
        else:
            self.problem("title.logo", "missing")
        spots = title.get("spots")
        if not isinstance(spots, list):
            self.problem("title.spots", "needs a list of world spots")
            spots = []
        for index, spot in enumerate(spots):
            where = f"title.spots[{index}]"
            if not isinstance(spot, dict) or not isinstance(spot.get("world"), str):
                self.problem(where, "needs an object with a world id")
                continue
            where = f"title.spots.{spot['world']}"
            self.check_pin(spot.get("pin", []), f"{where}.pin")
            if spot.get("motion") not in look_format().motions:
                self.problem(f"{where}.motion", f"is one of {', '.join(look_format().motions)}")
            if spot.get("effect") not in look_format().title_effects:
                self.problem(f"{where}.effect", f"is one of {', '.join(look_format().title_effects)}")
            for key in ("prop", "standIn"):
                if isinstance(spot.get(key), dict):
                    self.check_sprite(spot[key], f"{where}.{key}", stands_on_table=True)
                else:
                    self.problem(f"{where}.{key}", "missing")
        creatures = title.get("creatures", [])
        if not isinstance(creatures, list):
            self.problem("title.creatures", "needs a list")
            creatures = []
        for index, creature in enumerate(creatures):
            if not isinstance(creature, dict) or not isinstance(creature.get("name"), str):
                self.problem(f"title.creatures[{index}]", "needs an object with a name")
                continue
            where = f"title.creatures.{creature['name']}"
            self.check_pin(creature.get("pin", []), f"{where}.pin")
            self.check_sprite(creature, where, stands_on_table=True)

    def check_scale(self, owner: dict, where: str) -> None:
        scale = owner.get(where.rsplit(".", 1)[1], DEFAULT_SHIP_SCALE)
        if not isinstance(scale, (int, float)) or isinstance(scale, bool) or not 0.25 <= scale <= 4:
            self.problem(where, "is the sprite's file size over its box size, from 0.25 to 4")

    def check_pin(self, pin: object, where: str) -> None:
        if not isinstance(pin, list) or not all(edge in TITLE_EDGES for edge in pin):
            self.problem(where, f"is a list of the edges {', '.join(TITLE_EDGES)}")

    def check_sprite(self, sprite: dict, where: str, stands_on_table: bool) -> None:
        for key, count in (("box", 4), ("bbox", 4)) + ((("base", 2),) if stands_on_table else ()):
            value = sprite.get(key)
            if not (isinstance(value, list) and len(value) == count
                    and all(isinstance(v, (int, float)) and not isinstance(v, bool) for v in value)):
                self.problem(f"{where}.{key}", f"needs {count} numbers")
        if stands_on_table and (not isinstance(sprite.get("z"), int) or isinstance(sprite.get("z"), bool)):
            self.problem(f"{where}.z", "needs the draw order as a whole number")
        if "shipScale" in sprite:
            self.check_scale(sprite, f"{where}.shipScale")
        entries = sprite.get("image")
        if not isinstance(entries, dict):
            self.problem(f"{where}.image", f"needs an entry per variant ({', '.join(self.variants)})")
            return
        for extra in set(entries) - set(self.variants):
            self.problem(f"{where}.image.{extra}", "is not one of the look's variants")
        for variant in self.variants:
            entry = entries.get(variant)
            at = f"{where}.image.{variant}"
            if not isinstance(entry, dict):
                self.problem(at, "missing")
                continue
            if "from" in entry:
                allowed = SPRITE_DERIVED_KEYS
                if entry["from"] == variant or entry["from"] not in self.variants \
                        or not isinstance(entries.get(entry["from"]), dict) or "source" not in entries[entry["from"]]:
                    self.problem(at, "'from' must name another variant that has its own source")
                if "keepGlow" in entry and not isinstance(entry["keepGlow"], bool):
                    self.problem(f"{at}.keepGlow", "is true or false")
            else:
                allowed = SPRITE_SOURCE_KEYS
                if not isinstance(entry.get("source"), str) or not entry["source"]:
                    self.problem(at, "has no source file yet")
                crop_like = entry.get("cropLike")
                if crop_like is not None and (crop_like == variant or crop_like not in self.variants
                                              or not isinstance(entries.get(crop_like), dict)
                                              or "source" not in entries[crop_like]):
                    self.problem(f"{at}.cropLike", "names another variant that has its own source")
            for key in set(entry) - allowed:
                self.problem(f"{at}.{key}", f"is not a setting here (use {', '.join(sorted(allowed))})")

    def check_size(self, value: object, where: str) -> None:
        if not (isinstance(value, list) and len(value) == 2 and all(isinstance(v, int) and v > 0 for v in value)):
            self.problem(where, "needs [width, height] in pixels")

    def check_frame(self, slot: str, frame: object) -> None:
        where = f"frames.{slot}"
        if slot not in look_format().slots:
            self.problem(where, f"is not a frame slot ({', '.join(look_format().slots)})")
            return
        if not isinstance(frame, dict):
            self.problem(where, "needs an object")
            return
        self.check_size(frame.get("size"), f"{where}.size")
        insets = frame.get("insets")
        if not (isinstance(insets, list) and len(insets) == 4 and all(isinstance(v, int) and v >= 0 for v in insets)):
            self.problem(f"{where}.insets", "needs four whole pixel counts: left, top, right, bottom")
        if not isinstance(frame.get("scale", 2), int):
            self.problem(f"{where}.scale", "needs a whole number")
        for key in ("edges", "center"):
            if key in frame and frame[key] not in look_format().fills:
                self.problem(f"{where}.{key}", f"is {', '.join(look_format().fills)}")
        if "seamless" in frame and (not isinstance(frame["seamless"], bool)
                                    or (frame["seamless"] and "tile" not in (frame.get("edges"), frame.get("center")))):
            self.problem(f"{where}.seamless", "is true or false, and only a frame whose edges or center tile can be "
                                              "made to meet itself")
        if "padding" in frame:
            self.check_padding(frame["padding"], insets, slot, f"{where}.padding")
        if "narrowPadding" in frame:
            if not isinstance(frame.get("padding"), list):
                self.problem(f"{where}.narrowPadding", "goes with a padding given in numbers; a measured padding "
                                                       "measures its narrow padding too")
            elif frame["narrowPadding"] == "measured":
                self.problem(f"{where}.narrowPadding", "is four whole pixel counts: left, top, right, bottom")
            else:
                self.check_padding(frame["narrowPadding"], insets, slot, f"{where}.narrowPadding")
        self.check_variants(frame.get("image"), f"{where}.image", FRAME_SOURCE_KEYS, grades=True)
        states = frame.get("states", {})
        if not isinstance(states, dict):
            self.problem(f"{where}.states", "needs an object of state names")
            return
        for state, entries in states.items():
            if state not in look_format().states:
                self.problem(f"{where}.states.{state}", f"is not a state ({', '.join(look_format().states)})")
            else:
                self.check_variants(entries, f"{where}.states.{state}", STATE_SOURCE_KEYS, grades=True)

    def check_padding(self, padding: object, insets: object, slot: str, where: str) -> None:
        if padding == "measured":
            if slot not in TEXT_FRAMES:
                self.problem(where, f"is measured against the text drawn on a frame, and no text is drawn on the {slot} "
                                    f"(it is measured on {', '.join(TEXT_FRAMES)})")
            return
        if not (isinstance(padding, list) and len(padding) == 4
                and all(isinstance(v, int) and not isinstance(v, bool) and v >= 0 for v in padding)):
            self.problem(where, "is \"measured\", or four whole pixel counts: left, top, right, bottom")
        elif isinstance(insets, list) and len(insets) == 4 and any(p > i for p, i in zip(padding, insets)):
            self.problem(where, f"{padding} reaches beyond the insets {insets}; a rim lies within the corners and "
                                "edges")

    def check_variants(self, entries: object, where: str, source_keys: set[str], grades: bool) -> None:
        variants = self.data["look"]["variants"]
        if not isinstance(entries, dict):
            self.problem(where, f"needs an entry per variant ({', '.join(variants)})")
            return
        for extra in set(entries) - set(variants):
            self.problem(f"{where}.{extra}", "is not one of the look's variants")
        for variant in variants:
            entry = entries.get(variant)
            at = f"{where}.{variant}"
            if not isinstance(entry, dict):
                self.problem(at, "missing")
                continue
            if "from" in entry:
                allowed = {"from", "grade"} if grades else {"from"}
                other = entries.get(entry["from"]) if isinstance(entry["from"], str) else None
                if entry["from"] == variant or entry["from"] not in variants:
                    self.problem(at, "'from' names another of the look's variants")
                elif not isinstance(other, dict) or "source" not in other:
                    self.problem(at, f"'from' must name a variant that has its own source; {entry['from']} has none")
            else:
                allowed = source_keys
                if not isinstance(entry.get("source"), str) or not entry["source"]:
                    self.problem(at, "has no source file yet")
            for key in set(entry) - allowed:
                self.problem(f"{at}.{key}", f"is not a setting here (use {', '.join(sorted(allowed))})")
            if "sha256" in entry and not (isinstance(entry["sha256"], str) and _SHA256.fullmatch(entry["sha256"])):
                self.problem(f"{at}.sha256", "needs 64 lower-case hex digits")
            if "grade" in entry and not isinstance(entry["grade"], str):
                self.problem(f"{at}.grade", "names a preset in grades.json")
            if "key" in entry and not (isinstance(entry["key"], str) and _KEY.fullmatch(entry["key"])):
                self.problem(f"{at}.key", "is 'auto' or #RRGGBB")
            if "opaque" in entry and not isinstance(entry["opaque"], bool):
                self.problem(f"{at}.opaque", "is true or false")
            if "alphaFloor" in entry and not (isinstance(entry["alphaFloor"], int) and 0 <= entry["alphaFloor"] < 255):
                self.problem(f"{at}.alphaFloor", "is a whole number from 0 to 254")
            if "cropLike" in entry and entry["cropLike"] != "image":
                self.problem(f"{at}.cropLike", "is \"image\": fit the state from its frame's normal art's box")
            if "blur" in entry and not (isinstance(entry["blur"], (int, float)) and entry["blur"] >= 0):
                self.problem(f"{at}.blur", "is a radius in pixels, 0 or more")
            if "interior" in entry:
                interior = entry["interior"]
                if not (isinstance(interior, dict) and isinstance(interior.get("grade"), str)
                        and isinstance(interior.get("inset"), int) and not isinstance(interior.get("inset"), bool)
                        and interior["inset"] >= 0 and set(interior) <= {"grade", "inset"}):
                    self.problem(f"{at}.interior", "is {\"grade\": a preset, \"inset\": the rim's width in pixels}")


# ----------------------------------------------------------------------------------------------------------------
# Building
# ----------------------------------------------------------------------------------------------------------------

@dataclass
class Built:
    """One built image, before it is written."""

    pixels: np.ndarray
    source_sha256: str
    operation: str
    record: dict = field(default_factory=dict)


class Builder:
    def __init__(self, manifest: Manifest) -> None:
        self.m = manifest
        self.problems: list[str] = []
        self.warnings: list[str] = []
        self.files: dict[str, Built] = {}
        # Each fitted normal frame's crop box and canvas size, by slot and variant, for state art fitted like it.
        self.crops: dict[tuple[str, str], tuple[tuple[int, int, int, int], tuple[int, int]]] = {}

    # -- sources ----------------------------------------------------------------------------------------------------

    def open_source(self, entry: dict, where: str, formats: tuple[str, ...] = ("PNG", "JPEG", "WEBP")):
        path = self.m.source(entry)
        source = load_image(path, formats)
        if entry.get("sha256") and entry["sha256"] != source.sha256:
            raise ArtError(f"{path} has SHA-256 {source.sha256}; the manifest pins {entry['sha256']}")
        if not entry.get("sha256"):
            self.warnings.append(f"{where}: the source isn't pinned; add \"sha256\": \"{source.sha256}\"")
        return source

    def grade(self, name: str):
        return find_grade(name, self.m.grades)

    def attempt(self, where: str, action) -> None:
        try:
            action()
        except ArtError as problem:
            self.problems.append(f"{where}: {problem}")

    @staticmethod
    def ordered(entries: dict, variants: list[str]) -> list[str]:
        """Variants with their own source first, then the ones derived from them."""
        return [v for v in variants if "source" in entries[v]] + [v for v in variants if "from" in entries[v]]

    # -- frames -----------------------------------------------------------------------------------------------------

    def frame_file(self, slot: str, state: str | None, variant: str) -> str:
        return f"frames/{slot}-{state}-{variant}.png" if state else f"frames/{slot}-{variant}.png"

    def build_frames(self) -> None:
        for slot in look_format().slots:
            frame = self.m.frames[slot]
            piece = FramePiece(slot, tuple(frame["size"]), tuple(frame["insets"]), frame.get("scale", 2),
                               frame.get("edges", "stretch"), frame.get("center", "stretch"))
            groups = [(None, frame["image"])] + list(frame.get("states", {}).items())
            seamless = bool(frame.get("seamless"))
            for state, entries in groups:
                for variant in self.ordered(entries, self.m.variants):
                    where = f"frames.{slot}" + (f".states.{state}" if state else ".image") + f".{variant}"
                    self.attempt(where, lambda e=entries[variant], s=state, v=variant, w=where:
                                 self.build_frame(piece, e, s, v, w, seamless))

    def build_frame(self, piece: FramePiece, entry: dict, state: str | None, variant: str, where: str,
                    seamless: bool = False) -> None:
        name = f"{piece.slot}{' ' + state if state else ''}"
        if "from" in entry:
            base = self.files.get(self.frame_file(piece.slot, state, entry["from"]))
            if base is None:
                raise ArtError(f"the {entry['from']} variant it derives from was not built")
            pixels, operation = base.pixels, f"Copied from the {entry['from']} {name}"
            if entry.get("grade"):
                pixels = grade_rgba8(base.pixels, entry["grade"], self.m.grades)
                operation = f"Graded '{entry['grade']}' from the {entry['from']} {name}"
            self.files[self.frame_file(piece.slot, state, variant)] = Built(
                pixels, base.source_sha256, operation, {"from": entry["from"], "grade": entry.get("grade")})
            return
        source = self.open_source(entry, where)
        floor = entry["alphaFloor"] / 255 if "alphaFloor" in entry else ALPHA_FLOOR
        crop = None
        if entry.get("cropLike"):
            normal = self.crops.get((piece.slot, variant))
            if normal is None:
                raise ArtError(f"it is fitted like the {variant} {piece.slot}'s normal art, which has no source of its "
                               "own or was not built")
            crop, canvas = normal
            width, height = source.image.width, source.image.height
            if (width, height) != canvas:
                # An edit of the normal art can come back a pixel or two off its canvas: the box follows the canvas.
                sx, sy = width / canvas[0], height / canvas[1]
                if max(abs(sx - 1), abs(sy - 1)) > CANVAS_TOLERANCE:
                    raise ArtError(f"its canvas is {width} x {height}, but the normal art's is {canvas[0]} x "
                                   f"{canvas[1]}; a state fitted like its normal art shares its canvas")
                crop = (round(crop[0] * sx), round(crop[1] * sy), min(width, round(crop[2] * sx)),
                        min(height, round(crop[3] * sy)))
        result = fit_piece(source.path, piece, key=entry.get("key"), opaque=entry.get("opaque", False), floor=floor,
                           crop=crop)
        if result.source.sha256 != source.sha256:
            raise ArtError(f"{source.path} changed while it was being read")
        if state is None:
            self.crops[(piece.slot, variant)] = (result.prepared.bbox, (source.image.width, source.image.height))
        if result.check.errors:
            raise ArtError("; ".join(result.check.errors))
        pixels, operation = result.rgba8, f"Fitted to {name} {piece.size[0]}x{piece.size[1]}"
        if entry.get("interior"):
            interior = entry["interior"]
            graded = grade_interior(pixels.astype(np.float64) / 255.0, self.grade(interior["grade"]), interior["inset"])
            pixels = to_rgba8(graded)
            operation += f", its inside {interior['inset']} px within the rim graded '{interior['grade']}'"
        if entry.get("grade"):
            pixels = grade_rgba8(pixels, entry["grade"], self.m.grades)
            operation += f", graded '{entry['grade']}'"
        x0, y0, x1, y1 = result.prepared.bbox
        if crop is not None:
            operation += ", from its normal art's box"
        warnings = result.check.warnings
        if seamless:
            pixels = to_rgba8(seamless_tiles(pixels.astype(np.float64) / 255.0, piece.insets, piece.edges, piece.center))
            operation += ", its tiled pieces made to meet themselves"
            warnings = check_frame(pixels.astype(np.float64) / 255.0, piece.insets, piece.edges, piece.center).warnings
        self.warnings += [f"{where}: {w}" for w in warnings]
        self.files[self.frame_file(piece.slot, state, variant)] = Built(pixels, source.sha256, operation, {
            "source": str(source.path), "source sha256": source.sha256,
            "background": result.prepared.background.describe(), "art": [x0, y0, x1, y1],
            "corner scale": round(result.plan.scale, 6), "middle": [round(v, 4) for v in result.plan.squeeze],
            "notes": result.notes, "warnings": warnings, "grade": entry.get("grade"),
            "cropLike": entry.get("cropLike"), "seamless": seamless})

    # -- scenes -----------------------------------------------------------------------------------------------------

    def build_scenes(self) -> None:
        scene = self.m.scene
        size = tuple(scene["size"])
        depth_size = tuple(scene["depthSize"]) if scene.get("depthSize") else (size[0] // 2, size[1] // 2)
        groups = [("scene", scene)] + [(room, entry) for room, entry in scene.get("rooms", {}).items()]
        for name, group in groups:
            where = "scene" if name == "scene" else f"scene.rooms.{name}"
            for variant in self.ordered(group["image"], self.m.variants):
                self.attempt(f"{where}.image.{variant}", lambda e=group["image"][variant], n=name, v=variant,
                             w=f"{where}.image.{variant}": self.build_scene(e, n, v, size, w))
            if "depth" in group:
                for variant in self.ordered(group["depth"], self.m.variants):
                    self.attempt(f"{where}.depth.{variant}", lambda e=group["depth"][variant], n=name, v=variant,
                                 w=f"{where}.depth.{variant}": self.build_depth(e, n, v, depth_size, w))
        if "thumbnail" in scene:
            for variant in self.m.variants:
                self.attempt(f"scene.thumbnail.{variant}", lambda v=variant: self.build_thumbnail(v))

    def scene_file(self, name: str, variant: str) -> str:
        extension = "jpg" if self.m.scene.get("format", "png") == "jpeg" else "png"
        return f"scene/scene-{variant}.{extension}" if name == "scene" else f"scene/{name}-{variant}.{extension}"

    def build_thumbnail(self, variant: str) -> None:
        """The scape picker's copy of the scene: the built scene resampled to the thumbnail size."""
        size = tuple(self.m.scene["thumbnail"]["size"])
        scene = self.files.get(self.scene_file("scene", variant))
        if scene is None:
            raise ArtError(f"the {variant} scene it is made from was not built")
        pixels = np.asarray(resize_rgb8(Image.fromarray(scene.pixels), size))
        self.files[self.scene_file("thumb", variant)] = Built(
            pixels, scene.source_sha256, f"Thumbnail {size[0]}x{size[1]} of the scene", {"from": "scene"})

    # -- particles ----------------------------------------------------------------------------------------------------

    @staticmethod
    def particle_file(variant: str) -> str:
        return f"particles/particles-{variant}.png"

    def build_particles(self) -> None:
        particles = self.m.data.get("particles")
        if not particles:
            return
        for variant in self.ordered(particles["image"], self.m.variants):
            self.attempt(f"particles.image.{variant}", lambda v=variant: self.build_sheet(particles, v))

    def build_sheet(self, particles: dict, variant: str) -> None:
        """Cuts a particle sheet into its grid's cells, cleans each cell's alpha (240 and up opaque, below 16 clear) and
        rebuilds the sheet with every cell at the cell size, each resampled on its own so no sprite bleeds into the
        next cell."""
        entry = particles["image"][variant]
        if "from" in entry:
            base = self.files.get(self.particle_file(entry["from"]))
            if base is None:
                raise ArtError(f"the {entry['from']} sheet it reuses was not built")
            self.files[self.particle_file(variant)] = Built(base.pixels, base.source_sha256, base.operation,
                                                            {"from": entry["from"]})
            return
        source = self.open_source(entry, f"particles.image.{variant}", formats=("PNG",))
        rgba = clean_sprite_alpha(rgba_array(source.image))
        columns, rows = particles["columns"], particles["rows"]
        cell = particles.get("cell", DEFAULT_PARTICLE_CELL)
        height, width = rgba.shape[:2]
        xs = [column * width // columns for column in range(columns + 1)]
        ys = [row * height // rows for row in range(rows + 1)]
        sheet = np.zeros((rows * cell, columns * cell, 4))
        empty = []
        for row in range(rows):
            for column in range(columns):
                piece = rgba[ys[row]:ys[row + 1], xs[column]:xs[column + 1]]
                if not (piece[..., 3] > 0).any():
                    empty.append(row * columns + column + 1)
                sheet[row * cell:(row + 1) * cell, column * cell:(column + 1) * cell] = resize_rgba(piece, (cell, cell))
        if empty:
            raise ArtError(f"the sheet's frames {', '.join(map(str, empty))} are empty; every cell of the "
                           f"{columns} x {rows} grid holds a sprite")
        self.files[self.particle_file(variant)] = Built(
            to_rgba8(sheet), source.sha256, f"Particle sheet {columns}x{rows} at {cell} px a frame", {
                "source": str(source.path), "source sha256": source.sha256,
                "source size": [width, height], "cell": cell})

    @staticmethod
    def depth_file(name: str, variant: str) -> str:
        return f"scene/depth-{variant}.png" if name == "scene" else f"scene/{name}-depth-{variant}.png"

    def build_scene(self, entry: dict, name: str, variant: str, size: tuple[int, int], where: str) -> None:
        if "from" in entry:
            base = self.files.get(self.scene_file(name, entry["from"]))
            if base is None:
                raise ArtError(f"the {entry['from']} variant it derives from was not built")
            pixels, operation = base.pixels, f"Copied from the {entry['from']} scene"
            if entry.get("grade"):
                graded = apply_grade(base.pixels / 255.0, self.grade(entry["grade"]))
                pixels, operation = to_unit8(graded), f"Graded '{entry['grade']}' from the {entry['from']} scene"
            self.files[self.scene_file(name, variant)] = Built(pixels, base.source_sha256, operation,
                                                               {"from": entry["from"], "grade": entry.get("grade")})
            return
        source = self.open_source(entry, where)
        if widescreen_title(name, *source.image.size):
            size = (size[0], round(size[0] * source.image.height / source.image.width))
        else:
            check_master_shape(source.image.width, source.image.height, str(source.path))
        rgb_array(source.image, str(source.path))
        if source.image.width < size[0]:
            self.warnings.append(f"{where}: the source ({source.image.width} x {source.image.height}) is smaller "
                                 f"than the shipped {size[0]} x {size[1]} and is enlarged; upscale the master first")
        pixels = np.asarray(resize_rgb8(source.image, size))
        operation = f"Scene at {size[0]}x{size[1]}"
        if entry.get("grade"):
            pixels = to_unit8(apply_grade(pixels / 255.0, self.grade(entry["grade"])))
            operation += f", graded '{entry['grade']}'"
        self.files[self.scene_file(name, variant)] = Built(pixels, source.sha256, operation, {
            "source": str(source.path), "source sha256": source.sha256,
            "source size": [source.image.width, source.image.height], "grade": entry.get("grade")})

    def build_depth(self, entry: dict, name: str, variant: str, size: tuple[int, int], where: str) -> None:
        if "from" in entry:
            base = self.files.get(self.depth_file(name, entry["from"]))
            if base is None:
                raise ArtError(f"the {entry['from']} depth map it reuses was not built")
            self.files[self.depth_file(name, variant)] = Built(base.pixels, base.source_sha256, base.operation,
                                                               {"from": entry["from"]})
            return
        source = self.open_source(entry, where, formats=("PNG",))
        values = grey_array(source.image, str(source.path))
        painting = self.files.get(self.scene_file(name, variant))
        if painting is not None:
            height, width = painting.pixels.shape[:2]
            if widescreen_title(name, width, height):
                size = (size[0], round(size[0] * height / width))
        aspect = source.image.width / source.image.height
        if abs(size[0] / size[1] - aspect) > DEPTH_ASPECT_TOLERANCE * aspect:
            raise ArtError(f"the depth source is {source.image.width} x {source.image.height}, which doesn't have "
                           f"the {size[0]} x {size[1]} depth size's shape")
        blur = float(entry.get("blur", 0))
        pixels = np.asarray(ship_map(values, size, blur))
        self.files[self.depth_file(name, variant)] = Built(
            pixels, source.sha256, f"Depth map at {size[0]}x{size[1]}" + (f", blur {blur:g}" if blur else ""),
            {"source": str(source.path), "source sha256": source.sha256, "blur": blur})

    # -- the title ----------------------------------------------------------------------------------------------------

    def build_title(self) -> None:
        """Cuts every title sprite (logo, props, stand-ins, creatures) and records each one's footprint."""
        title = self.m.data.get("title")
        if not title:
            return
        self.footprints: dict[str, float] = {}
        scale = float(title.get("shipScale", DEFAULT_SHIP_SCALE))
        self.attempt("title.logo", lambda: self.build_sprite(title["logo"], "logo", "title.logo", scale, False))
        for spot in title["spots"]:
            world = spot["world"]
            for key, name in (("prop", f"{world}-prop"), ("standIn", f"{world}-standin")):
                where = f"title.spots.{world}.{key}"
                self.attempt(where, lambda s=spot[key], n=name, w=where: self.build_sprite(s, n, w, scale, True))
        for creature in title.get("creatures", []):
            where = f"title.creatures.{creature['name']}"
            self.attempt(where, lambda c=creature, w=where: self.build_sprite(c, c["name"], w, scale, True))

    @staticmethod
    def sprite_file(name: str, variant: str) -> str:
        return f"title/{name}-{variant}.png"

    def build_sprite(self, sprite: dict, name: str, where: str, default_scale: float, stands_on_table: bool) -> None:
        box = sprite["box"]
        scale = float(sprite.get("shipScale", default_scale))
        size = (max(1, round(box[2] * scale)), max(1, round(box[3] * scale)))
        entries = sprite["image"]
        cleaned: dict[str, np.ndarray] = {}
        boxes: dict[str, tuple[int, int, int, int]] = {}
        for variant in self.ordered(entries, self.m.variants):
            entry = entries[variant]
            at = f"{where}.image.{variant}"
            if "from" in entry:
                base = self.files.get(self.sprite_file(name, entry["from"]))
                if base is None:
                    raise ArtError(f"{at}: the {entry['from']} sprite it derives from was not built")
                pixels, operation = base.pixels, f"Copied from the {entry['from']} sprite"
                if entry.get("grade"):
                    light = base.pixels.astype(np.float64) / 255.0
                    graded = apply_grade(light, self.grade(entry["grade"]))
                    if entry.get("keepGlow"):
                        mask = glow_mask(light)[..., None]
                        graded[..., :3] = graded[..., :3] * (1 - mask) + light[..., :3] * mask
                    pixels = to_rgba8(graded)
                    operation = f"Graded '{entry['grade']}' from the {entry['from']} sprite" + \
                        (", its glow kept" if entry.get("keepGlow") else "")
                self.files[self.sprite_file(name, variant)] = Built(
                    pixels, base.source_sha256, operation,
                    {"from": entry["from"], "grade": entry.get("grade"), "keepGlow": bool(entry.get("keepGlow"))})
                continue
            source = self.open_source(entry, at, formats=("PNG",))
            rgba = clean_sprite_alpha(rgba_array(source.image))
            cleaned[variant] = rgba
            own = sprite_bbox(rgba)
            boxes[variant] = own
            crop = boxes[entry["cropLike"]] if entry.get("cropLike") else own
            if not entry.get("cropLike"):
                expected = tuple(sprite["bbox"])
                if max(abs(a - b) for a, b in zip(own, expected)) > BBOX_TOLERANCE:
                    raise ArtError(f"{at}: the art's visible box is {list(own)}, but the layout measured "
                                   f"{list(expected)}; is this the sprite the layout was made for?")
            pixels = to_rgba8(cut_sprite(rgba, crop, size))
            operation = f"Sprite {size[0]}x{size[1]} from its visible box {list(crop)}"
            self.files[self.sprite_file(name, variant)] = Built(pixels, source.sha256, operation, {
                "source": str(source.path), "source sha256": source.sha256, "box": list(crop), "size": list(size),
                "cropLike": entry.get("cropLike")})
        if stands_on_table:
            first = self.ordered(entries, self.m.variants)[0]
            built = self.files[self.sprite_file(name, first)].pixels.astype(np.float64) / 255.0
            self.footprints[name] = round(footprint_width(built) / scale, 1)

    # -- look.json --------------------------------------------------------------------------------------------------

    def title_json(self) -> dict:
        title = self.m.data["title"]
        variants = self.m.variants

        def sprite(entry: dict, name: str, stands_on_table: bool) -> dict:
            out: dict[str, object] = {"image": {v: self.sprite_file(name, v) for v in variants}, "box": entry["box"]}
            if stands_on_table:
                out.update({"base": entry["base"], "footprint": self.footprints[name], "z": entry["z"]})
            return out

        logo = sprite(title["logo"], "logo", False)
        if title["logo"].get("pin"):
            logo["pin"] = title["logo"]["pin"]
        spots = []
        for spot in title["spots"]:
            world = spot["world"]
            spots.append({"world": world, "pin": spot.get("pin", []), "motion": spot["motion"], "effect": spot["effect"],
                          "prop": sprite(spot["prop"], f"{world}-prop", True),
                          "standIn": sprite(spot["standIn"], f"{world}-standin", True)})
        creatures = []
        for creature in title.get("creatures", []):
            entry = {"name": creature["name"], "pin": creature.get("pin", []),
                     **sprite(creature, creature["name"], True)}
            if "letter" in creature:
                entry["letter"] = creature["letter"]
            creatures.append(entry)
        return {"size": title["size"], "shadow": title["shadow"], "logo": logo, "spots": spots, "creatures": creatures}

    def padding(self, slot: str, frame: dict) -> tuple[list[int], list[int] | None]:
        """A frame's padding and narrow padding as the manifest gives them, or both measured on its built normal art
        in every variant against the text colors of that variant drawn on it."""
        if frame["padding"] != "measured":
            narrow = frame.get("narrowPadding")
            return list(frame["padding"]), None if narrow is None else list(narrow)
        pictures = [(self.files[self.frame_file(slot, None, v)].pixels.astype(np.float64) / 255.0,
                     text_colors(self.m.data["colors"][v], slot)) for v in self.m.variants]
        insets, scale = tuple(frame["insets"]), frame.get("scale", 2)
        try:
            return frame_padding(pictures, insets, scale), frame_padding(pictures, insets, scale, narrow=True)
        except ArtError as problem:
            raise ArtError(f"frames.{slot}.padding: {problem}") from None

    def look_json(self) -> dict:
        m, variants = self.m, self.m.variants
        scene = m.scene

        def per_variant(file_for, *args) -> dict:
            return {v: file_for(*args, v) for v in variants}

        scene_json: dict[str, object] = {"image": per_variant(self.scene_file, "scene")}
        if "depth" in scene:
            scene_json["depth"] = per_variant(self.depth_file, "scene")
        if scene.get("rooms"):
            scene_json["rooms"] = {}
            for room, entry in scene["rooms"].items():
                room_json = {"image": per_variant(self.scene_file, room)}
                if "depth" in entry:
                    room_json["depth"] = per_variant(self.depth_file, room)
                scene_json["rooms"][room] = room_json
        if "thumbnail" in scene:
            scene_json["thumbnail"] = per_variant(self.scene_file, "thumb")
        for key in ("safeArea", "contentArea", "parallax", "depthOfField", "vignette", "tint"):
            if key in scene:
                scene_json[key] = scene[key]
        frames_json = {}
        for slot in look_format().slots:
            frame = m.frames[slot]
            entry: dict[str, object] = {"image": {v: self.frame_file(slot, None, v) for v in variants},
                                        "insets": frame["insets"]}
            if "padding" in frame:
                padding, narrow = self.padding(slot, frame)
                entry["padding"] = padding
                if narrow is not None:
                    entry["narrowPadding"] = narrow
            entry["scale"] = frame.get("scale", 2)
            for key in ("edges", "center"):
                if key in frame:
                    entry[key] = frame[key]
            if frame.get("states"):
                entry["states"] = {s: {v: self.frame_file(slot, s, v) for v in variants} for s in frame["states"]}
            frames_json[slot] = entry
        look = m.look
        result: dict[str, object] = {
            "schema": 1, "id": look["id"], "name": look["name"], "kind": look["kind"], "placeholder": False,
            "styles": look.get("styles", []), "defaultFor": look.get("defaultFor", [])}
        if "season" in look:
            result["season"] = look["season"]
        result["variants"] = variants
        if "ambient" in look:
            result["ambient"] = look["ambient"]
        else:
            particles = m.data["particles"]
            result["particles"] = {"image": per_variant(lambda v: self.particle_file(v)),
                                   "columns": particles["columns"], "rows": particles["rows"],
                                   "emitters": particles["emitters"]}
        result.update({"scene": scene_json, "frames": frames_json, "colors": m.data["colors"]})
        if "celebration" in m.data:
            result["celebration"] = m.data["celebration"]
        if m.data.get("title"):
            result["title"] = self.title_json()
        return result

    # -- the whole look ---------------------------------------------------------------------------------------------

    def build(self, folder: Path) -> dict:
        """Builds every piece into folder (which must be new), validates it and returns the build record."""
        self.build_frames()
        self.build_scenes()
        self.build_particles()
        self.build_title()
        if self.problems:
            raise ArtError("the look can't be built:\n  " + "\n  ".join(self.problems))
        folder.mkdir(parents=True)
        records = []
        quality = int(self.m.scene.get("quality", JPEG_QUALITY))
        for relative in sorted(self.files):
            built = self.files[relative]
            comment = art_comment(built.source_sha256, built.operation)
            if relative.endswith(".jpg"):
                digest = write_jpeg(Image.fromarray(built.pixels), folder / relative, comment, quality)
            else:
                digest = write_png(Image.fromarray(built.pixels), folder / relative, comment)
            records.append({"file": relative, "sha256": digest, "operation": built.operation, **built.record})
        text = json.dumps(self.look_json(), indent=2, ensure_ascii=False) + "\n"
        (folder / "look.json").write_text(text, encoding="utf-8", newline="\n")
        problems = validate_look(folder, pipeline=True)
        if problems:
            raise ArtError("the built look fails validation:\n  " + "\n  ".join(problems))
        # A token below 4.5:1 on a face it is drawn on is a warning (--strict refuses it): the readability gates judge
        # the screens themselves, where a token may never meet the worst patch of a face.
        self.warnings += [f"color tokens: {problem}" for problem in token_problems(folder)]
        return {
            "tool": "tools/art-pipeline/build_look.py", "aiAssisted": True,
            "manifest": {"path": str(self.m.path), "sha256": sha256_file(self.m.path)},
            "look": self.m.id, "files": records,
            "look.json sha256": sha256_file(folder / "look.json"),
            "warnings": self.warnings,
            "versions": {"python": platform.python_version(), "numpy": np.__version__, "pillow": PIL.__version__},
        }


def build_into(manifest: Manifest, folder: Path) -> dict:
    return Builder(manifest).build(folder)


def compare(shipped: Path, fresh: Path) -> list[str]:
    """Every difference between two folders: files only on one side, and files whose bytes differ."""
    def listing(root: Path) -> set[str]:
        return {p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file()} if root.is_dir() else set()
    have, want = listing(shipped), listing(fresh)
    differences = [f"{name}: in {shipped} but not built from the manifest" for name in sorted(have - want)]
    differences += [f"{name}: built from the manifest but missing from {shipped}" for name in sorted(want - have)]
    differences += [f"{name}: differs from what the manifest builds" for name in sorted(have & want)
                    if not filecmp.cmp(shipped / name, fresh / name, shallow=False)]
    return differences


def install(built: Path, target: Path) -> None:
    """Makes target hold exactly the built files: stale files are removed, every built file is written."""
    if target.exists():
        if not target.is_dir() or (any(target.iterdir()) and not (target / "look.json").is_file()):
            raise ArtError(f"{target} exists and is not a look folder; refusing to replace it")
        wanted = {p.relative_to(built) for p in built.rglob("*") if p.is_file()}
        for path in sorted(target.rglob("*"), reverse=True):
            relative = path.relative_to(target)
            if path.is_file() and relative not in wanted:
                path.unlink()
            elif path.is_dir() and not any(path.iterdir()):
                path.rmdir()
    for path in sorted(built.rglob("*")):
        destination = target / path.relative_to(built)
        if path.is_dir():
            destination.mkdir(parents=True, exist_ok=True)
        else:
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, destination)


# ----------------------------------------------------------------------------------------------------------------
# Starting a manifest from a look
# ----------------------------------------------------------------------------------------------------------------

def init_manifest(look: Path) -> dict:
    """A manifest from an existing look: sizes, insets, fills, states, layout and colors; sources left empty.

    The first variant gets its own sources. Frames of the other variants derive from it by the lamplight grade and
    their depth maps reuse its depth map; each scene variant has a source of its own (each is painted separately)."""
    folder = look_folder(look)
    data = read_look_json(folder)
    variants = list(data["variants"])
    first = variants[0]
    scene = data["scene"]

    def size_of(value: object) -> list[int]:
        return list(image_header(folder / next(iter(variant_paths(value, variants).values())), allow_jpeg=True)[:2])

    def graded() -> dict:
        return {v: {"source": None} if v == first else {"from": first, "grade": DEFAULT_GRADE} for v in variants}

    def depths() -> dict:
        return {v: {"source": None, "blur": 0} if v == first else {"from": first} for v in variants}

    scene_json: dict[str, object] = {"size": size_of(scene["image"]),
                                     "depthSize": size_of(scene["depth"]) if "depth" in scene else None,
                                     "image": {v: {"source": None} for v in variants}}
    if "depth" in scene:
        scene_json["depth"] = depths()
    if scene.get("rooms"):
        scene_json["rooms"] = {room: {"image": {v: {"source": None} for v in variants},
                                      **({"depth": depths()} if "depth" in entry else {})}
                               for room, entry in scene["rooms"].items()}
    if "thumbnail" in scene:
        scene_json["thumbnail"] = {"size": size_of(scene["thumbnail"])}
    for key in ("safeArea", "contentArea", "parallax", "depthOfField", "vignette", "tint"):
        if key in scene:
            scene_json[key] = scene[key]
    if str(next(iter(variant_paths(scene["image"], variants).values()))).endswith(".jpg"):
        scene_json["format"] = "jpeg"
    frames = {}
    for slot, frame in data["frames"].items():
        entry: dict[str, object] = {"size": size_of(frame["image"]), "insets": frame["insets"],
                                    "scale": frame.get("scale", 1)}
        for key in ("padding", "narrowPadding", "edges", "center"):
            if key in frame:
                entry[key] = frame[key]
        entry["image"] = graded()
        if frame.get("states"):
            entry["states"] = {state: graded() for state in frame["states"]}
        frames[slot] = entry
    look_keys = ("id", "name", "kind", "styles", "defaultFor", "season", "variants", "ambient")
    manifest = {"schema": 1, "look": {k: data[k] for k in look_keys if k in data}, "sources": ".", "scene": scene_json,
                "frames": frames, "colors": data["colors"]}
    if "particles" in data:
        particles = data["particles"]
        width = size_of(particles["image"])[0]
        manifest["particles"] = {"image": {v: {"source": None} for v in variants}, "columns": particles["columns"],
                                 "rows": particles["rows"], "cell": width // max(1, particles["columns"]),
                                 "emitters": particles["emitters"]}
    if "celebration" in data:
        manifest["celebration"] = data["celebration"]
    if "title" in data:
        manifest["title"] = init_title(data["title"], variants)
    return manifest


def init_title(title: dict, variants: list[str]) -> dict:
    """A title manifest from a look's title: the layout as it ships, every source left empty. The source boxes and the
    ship scale are not in look.json, so they are left for the art's layout to fill in."""
    first = variants[0]

    def sprite(entry: dict) -> dict:
        out = {"image": {v: {"source": None} if v == first else {"from": first, "grade": DEFAULT_GRADE} for v in variants},
               "box": entry["box"], "bbox": None}
        for key in ("base", "z", "pin", "letter"):
            if key in entry:
                out[key] = entry[key]
        return out

    spots = [{"world": spot["world"], "pin": spot.get("pin", []), "motion": spot["motion"], "effect": spot["effect"],
              "prop": sprite(spot["prop"]), "standIn": sprite(spot["standIn"])} for spot in title["spots"]]
    creatures = [{"name": creature["name"], **sprite(creature)} for creature in title.get("creatures", [])]
    return {"size": title["size"], "shipScale": DEFAULT_SHIP_SCALE, "shadow": title["shadow"],
            "logo": sprite(title["logo"]), "spots": spots, "creatures": creatures}


# ----------------------------------------------------------------------------------------------------------------
# Command line
# ----------------------------------------------------------------------------------------------------------------

def run_build(args: argparse.Namespace) -> int:
    manifest = Manifest(Path(args.manifest))
    out = Path(args.out).resolve()
    with tempfile.TemporaryDirectory(prefix=f"baffleword-look-{manifest.id}-") as temp:
        builder = Builder(manifest)
        record = builder.build(Path(temp) / manifest.id)
        for warning in builder.warnings:
            print(f"warning: {warning}")
        if args.strict and builder.warnings:
            print(f"not written: {len(builder.warnings)} warning(s) (--strict)")
            return 1
        install(Path(temp) / manifest.id, out / manifest.id)
    if args.report:
        outside_looks(Path(args.report), "--report").write_text(json.dumps(record, indent=2) + "\n",
                                                                encoding="utf-8", newline="\n")
    print(f"built {len(record['files']) + 1} files into {out / manifest.id}; it passes the look checks; "
          f"{len(builder.warnings)} warning(s)")
    return 0


def run_check(args: argparse.Namespace) -> int:
    manifest = Manifest(Path(args.manifest))
    target = Path(args.out).resolve() / manifest.id
    with tempfile.TemporaryDirectory(prefix=f"baffleword-look-{manifest.id}-") as temp:
        fresh = Path(temp) / manifest.id
        record = Builder(manifest).build(fresh)
        differences = compare(target, fresh)
    problems = validate_look(target, pipeline=True) if target.is_dir() else [f"{target} does not exist"]
    for line in differences + problems:
        print(line)
    print(f"{len(record['files']) + 1} files built from {manifest.path.name}; {len(differences)} differ from "
          f"{target}; {len(problems)} look problem(s)")
    return 1 if differences or problems else 0


def run_init(args: argparse.Namespace) -> int:
    target = Path(args.manifest)
    if target.exists() and not args.force:
        raise ArtError(f"{target} exists; pass --force to replace it")
    manifest = init_manifest(Path(args.init_from))
    outside_looks(target, "the manifest").write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n",
                                                     encoding="utf-8", newline="\n")
    print(f"wrote {target}: fill in every \"source\" (relative to the manifest's folder), then build")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("manifest", help="the look manifest (JSON)")
    parser.add_argument("--out", default=str(LOOKS_DIR), help="the Looks folder (default: the game's)")
    parser.add_argument("--check", action="store_true", help="build into a temporary folder and compare with --out")
    parser.add_argument("--report", help="write the build record (sources, hashes, operations) as JSON")
    parser.add_argument("--strict", action="store_true", help="treat warnings as errors")
    parser.add_argument("--init-from", help="write a manifest from this look folder instead of building")
    parser.add_argument("--force", action="store_true", help="with --init-from, replace an existing manifest")
    args = parser.parse_args(argv)
    try:
        if args.init_from:
            return run_init(args)
        return run_check(args) if args.check else run_build(args)
    except ArtError as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
