# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Tests for the art pipeline. Standard-library unittest, so they run in isolated mode, and pytest collects them too:

  python -I tools/art-pipeline/test_art_pipeline.py
  python -m pytest tools/art-pipeline

They cover the fit maths, background detection (painted checkerboards, flat colors, near-transparent haze),
premultiplied resampling without dark fringes, the 9-slice checks, the grades (with their ceiling and the interior
grade), depth normalization, the upscaler's post-processing and device detection, download verification, the look
validator (titles and the world and scape additions included), the token check, building a whole look from a
manifest (JPEG scenes, the title's sprites, a world's trophy stage, thumbnail, particle sheet and state art fitted
like its normal art included) with --check round trips, and building trimmed, paged WebP sprite sheets from a pinned
manifest (every frame drawn back exactly, the pins, the grid, the page limit and --check). They use synthetic images and the shipped looks in the
repository only: no downloads, no model, no GPU.
"""

from __future__ import annotations

import contextlib
import hashlib
import io
import json
import shutil
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.dont_write_bytecode = True                          # no __pycache__ beside the scripts
sys.path.append(str(Path(__file__).resolve().parent))   # python -I leaves the script's folder off the path

import numpy as np                                      # noqa: E402
from PIL import Image                                   # noqa: E402

import art_common as ac                                 # noqa: E402
import build_look                                       # noqa: E402
import build_sprites                                    # noqa: E402
import depth                                            # noqa: E402
import fetch_tools                                      # noqa: E402
import fit_frame                                        # noqa: E402
import padding                                          # noqa: E402
import tokens                                           # noqa: E402
import upscale                                          # noqa: E402

TABLETOP = ac.DEFAULT_LOOK


def quiet(function, *args):
    """Calls a command-line main and returns its exit code and printed output."""
    out, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
        code = function(*args)
    return code, out.getvalue() + err.getvalue()


def placeholder(slot: str, variant: str = "light", state: str | None = None) -> np.ndarray:
    name = f"{slot}-{state}-{variant}.png" if state else f"{slot}-{variant}.png"
    with Image.open(TABLETOP / "frames" / name) as image:
        return ac.rgba_array(image)


def rounded_rect(width: int, height: int, radius: float, color=(0.4, 0.25, 0.1)) -> np.ndarray:
    """An anti-aliased rounded rectangle filling the image, by supersampling."""
    s = 4
    yy, xx = np.mgrid[0:height * s, 0:width * s]
    x, y = (xx + 0.5) / s, (yy + 0.5) / s
    cx = np.clip(x, radius, width - radius)
    cy = np.clip(y, radius, height - radius)
    inside = ((x - cx) ** 2 + (y - cy) ** 2 <= radius ** 2).astype(np.float64)
    alpha = inside.reshape(height, s, width, s).mean(axis=(1, 3))
    rgba = np.zeros((height, width, 4))
    rgba[..., :3] = color
    rgba[..., 3] = alpha
    return rgba


def on_canvas(art: np.ndarray, width: int, height: int, x: int, y: int) -> np.ndarray:
    canvas = np.zeros((height, width, 4))
    canvas[y:y + art.shape[0], x:x + art.shape[1]] = art
    return canvas


def checkerboard(width: int, height: int, cell: int, light=0.98, dark=0.8) -> np.ndarray:
    yy, xx = np.mgrid[0:height, 0:width]
    value = np.where((xx // cell + yy // cell) % 2 == 0, light, dark)
    return np.dstack([value, value, value, np.ones_like(value)])


def over(rgba: np.ndarray, background) -> np.ndarray:
    """Composites straight RGBA over an opaque color or image, as a generator that paints its background does."""
    alpha = rgba[..., 3:4]
    back = np.broadcast_to(np.asarray(background, dtype=np.float64)[..., :3], rgba.shape[:2] + (3,))
    return np.dstack([rgba[..., :3] * alpha + back * (1 - alpha), np.ones(rgba.shape[:2])])


def save(rgba: np.ndarray, path: Path) -> Path:
    Image.fromarray(ac.to_rgba8(rgba)).save(path)
    return path


# ----------------------------------------------------------------------------------------------------------------
# Fit maths
# ----------------------------------------------------------------------------------------------------------------

class FitMathsTests(unittest.TestCase):
    def test_art_of_the_pieces_shape_scales_the_same_everywhere(self):
        plan = ac.plan_fit((10, 20, 394, 212), (192, 96), (28, 28, 28, 28))
        self.assertAlmostEqual(plan.scale, 0.5)
        self.assertEqual(plan.xs, (10, 66, 338, 394))
        self.assertEqual(plan.ys, (20, 76, 156, 212))
        self.assertEqual(tuple(round(v, 9) for v in plan.squeeze), (1.0, 1.0))
        self.assertAlmostEqual(plan.shape_mismatch, 0.0)

    def test_wider_art_keeps_its_corners_and_squeezes_only_the_middle(self):
        plan = ac.plan_fit((0, 0, 600, 200), (192, 96), (28, 28, 28, 28))
        self.assertAlmostEqual(plan.scale, 0.48)
        self.assertAlmostEqual(plan.xs[1], 28 / 0.48)
        self.assertAlmostEqual(plan.xs[2], 600 - 28 / 0.48)
        self.assertAlmostEqual(plan.squeeze[0], (136 / (600 - 56 / 0.48)) / 0.48)
        self.assertAlmostEqual(plan.squeeze[1], 1.0)
        self.assertAlmostEqual(plan.shape_mismatch, 0.5)

    def test_corner_cuts_always_fit_inside_the_art(self):
        for bbox in ((0, 0, 1000, 100), (0, 0, 100, 1000), (5, 5, 37, 21)):
            plan = ac.plan_fit(bbox, (192, 96), (28, 30, 26, 20))
            self.assertLessEqual(plan.xs[1], plan.xs[2])
            self.assertLessEqual(plan.ys[1], plan.ys[2])

    def test_insets_that_leave_no_centre_are_refused(self):
        with self.assertRaisesRegex(ac.ArtError, "leave no center"):
            ac.plan_fit((0, 0, 400, 200), (192, 96), (96, 10, 96, 10))

    def test_fitting_art_of_the_pieces_shape_equals_one_plain_resize(self):
        rng = np.random.default_rng(1)
        smooth = Image.fromarray((rng.random((24, 48, 4)) * 255).astype(np.uint8)).resize((384, 192), Image.BICUBIC)
        rgba = np.asarray(smooth, dtype=np.float64) / 255
        plan = ac.plan_fit((0, 0, 384, 192), (192, 96), (28, 28, 28, 28))
        fitted = ac.fit_nine_slice(rgba, plan)
        whole = ac.resize_rgba(rgba, (192, 96))
        self.assertLess(np.abs(ac.premultiply(fitted) - ac.premultiply(whole)).max(), 1e-4)

    def test_corners_stay_round_when_the_art_is_wider_than_the_piece(self):
        art = rounded_rect(600, 200, 60)                # quarter circles in the corners, 3:1 art for a 2:1 piece
        plan = ac.plan_fit((0, 0, 600, 200), (192, 96), (28, 28, 28, 28))
        corner = ac.fit_nine_slice(art, plan)[:28, :28, 3]
        stretched = ac.resize_rgba(art, (192, 96))[:28, :28, 3]
        self.assertLess(np.abs(corner - corner.T).max(), 0.02)      # still a quarter circle
        self.assertGreater(np.abs(stretched - stretched.T).max(), 0.1)   # a plain resize squashes it

    def test_art_is_found_on_a_larger_transparent_canvas(self):
        prepared = ac.prepare_art(on_canvas(rounded_rect(200, 100, 20), 500, 400, 120, 90))
        self.assertEqual(prepared.bbox, (120, 90, 320, 190))
        self.assertEqual(prepared.background.kind, "transparent")


# ----------------------------------------------------------------------------------------------------------------
# Backgrounds
# ----------------------------------------------------------------------------------------------------------------

class BackgroundTests(unittest.TestCase):
    def framed_on(self, background: np.ndarray) -> np.ndarray:
        return over(on_canvas(rounded_rect(300, 160, 30), background.shape[1], background.shape[0], 106, 112),
                    background)

    def test_a_painted_checkerboard_is_found_and_refused(self):
        for cell, (light, dark) in ((16, (1.0, 0.8)), (8, (0.93, 0.75)), (10, (0.85, 0.7))):
            image = self.framed_on(checkerboard(512, 384, cell, light, dark))
            background = ac.classify_background(image)
            self.assertEqual((background.kind, background.cell), ("checkerboard", cell))
            for key in (None, "auto"):
                with self.assertRaisesRegex(ac.ArtError, "checkerboard"):
                    ac.prepare_art(image, key=key)

    def test_stripes_gradients_and_scenes_are_not_checkerboards(self):
        yy, xx = np.mgrid[0:384, 0:512]
        rows = np.where((yy // 12) % 2 == 0, 0.95, 0.75)
        columns = np.where((xx // 12) % 2 == 0, 0.95, 0.75)
        gradient = xx / 511
        noise = np.random.default_rng(2).random((384, 512))
        for values in (rows, columns, gradient, noise):
            image = np.dstack([values, values, values, np.ones_like(values)])
            self.assertIsNone(ac.checkerboard_cell(image[..., :3]))

    def test_a_flat_background_is_refused_unless_it_is_keyed(self):
        art = on_canvas(rounded_rect(300, 160, 30, (0.2, 0.45, 0.25)), 512, 384, 106, 112)
        image = over(art, (1.0, 1.0, 1.0))
        self.assertEqual(ac.classify_background(image).kind, "flat")
        with self.assertRaisesRegex(ac.ArtError, "--key"):
            ac.prepare_art(image)
        keyed = ac.prepare_art(image, key="auto")
        self.assertEqual(keyed.bbox, (106, 112, 406, 272))
        self.assertEqual(keyed.rgba[0, 0, 3], 0.0)
        self.assertEqual(keyed.rgba[192, 256, 3], 1.0)
        edge = (keyed.rgba[..., 3] > 0.05) & (keyed.rgba[..., 3] < 0.95)
        self.assertTrue(edge.any())
        # The soft edge is matted and unmixed from the white it was painted on: no pale halo.
        self.assertLess(np.abs(keyed.rgba[edge][:, :3] - (0.2, 0.45, 0.25)).max(), 0.02)

    def test_keying_keeps_key_coloured_detail_inside_the_art(self):
        art = rounded_rect(300, 160, 30, (0.2, 0.45, 0.25))
        art[60:100, 120:180, :3] = 1.0                 # a white highlight, not connected to the border
        image = over(on_canvas(art, 512, 384, 106, 112), (1.0, 1.0, 1.0))
        keyed = ac.prepare_art(image, key="#FFFFFF")
        self.assertTrue((keyed.rgba[112 + 60:112 + 100, 106 + 120:106 + 180, 3] == 1.0).all())

    def test_opaque_art_needs_the_opaque_flag(self):
        noise = np.random.default_rng(3).random((200, 300))
        image = np.dstack([noise, noise * 0.5, noise * 0.2, np.ones_like(noise)])
        with self.assertRaisesRegex(ac.ArtError, "--opaque"):
            ac.prepare_art(image)
        self.assertEqual(ac.prepare_art(image, opaque=True).bbox, (0, 0, 300, 200))

    def test_a_near_transparent_haze_is_background(self):
        image = on_canvas(rounded_rect(200, 100, 20), 400, 300, 100, 100)
        image[..., 3] = np.maximum(image[..., 3], 6 / 255)
        background = ac.classify_background(image)
        self.assertTrue(background.haze)
        self.assertGreater(background.floor, 6 / 255)
        prepared = ac.prepare_art(image)
        self.assertEqual(prepared.bbox, (100, 100, 300, 200))
        self.assertEqual(prepared.rgba[0, 0, 3], 0.0)

    def test_art_that_touches_the_border_is_not_haze(self):
        # A circle meets its border at four points; the pipeline once took those for a haze and erased the art.
        circle = rounded_rect(112, 112, 56)
        background = ac.classify_background(circle)
        self.assertEqual((background.kind, background.haze), ("transparent", False))
        self.assertEqual(ac.prepare_art(circle).bbox, (0, 0, 112, 112))

    def test_a_clean_background_leaves_soft_edges_untouched(self):
        art = rounded_rect(200, 100, 20)
        prepared = ac.prepare_art(art)
        np.testing.assert_array_equal(prepared.rgba, art)

    def test_a_near_opaque_body_is_lifted_to_opaque(self):
        image = on_canvas(rounded_rect(200, 100, 20), 400, 300, 100, 100)
        image[..., 3] *= 253 / 255
        image[50:60, 50:350, 3] = 30 / 255              # a faint glow
        prepared = ac.prepare_art(image)
        self.assertAlmostEqual(prepared.rgba[150, 200, 3], 1.0)
        self.assertAlmostEqual(prepared.rgba[55, 200, 3], 30 / 253)
        self.assertTrue(any("253/255" in note for note in prepared.notes))


# ----------------------------------------------------------------------------------------------------------------
# Premultiplied resampling
# ----------------------------------------------------------------------------------------------------------------

class ResizeTests(unittest.TestCase):
    def red_square(self) -> np.ndarray:
        rgba = np.zeros((64, 64, 4))                    # transparent black around the art
        rgba[16:48, 16:48] = (1.0, 0.0, 0.0, 1.0)
        return rgba

    @staticmethod
    def darkest_edge(rgba: np.ndarray) -> float:
        visible = rgba[..., 3] > 0.02
        return float(rgba[..., 0][visible].min())

    def test_premultiplied_resizing_leaves_no_dark_fringe(self):
        out = ac.resize_rgba(self.red_square(), (23, 23))
        edge = (out[..., 3] > 0.02) & (out[..., 3] < 0.98)
        self.assertTrue(edge.any())
        self.assertGreater(self.darkest_edge(out), 0.99)
        self.assertLess(out[..., 1:3][out[..., 3] > 0.02].max(), 0.01)

    def test_the_fringe_check_catches_a_straight_alpha_resize(self):
        square = self.red_square()
        naive = np.dstack([ac.resize_plane(square[..., c], (23, 23)) for c in range(4)])
        self.assertLess(self.darkest_edge(np.clip(naive, 0, 1)), 0.9)

    def test_overshoot_never_leaves_the_valid_range(self):
        rng = np.random.default_rng(4)
        rgba = (rng.random((40, 40, 4)) > 0.5).astype(np.float64)
        out = ac.resize_rgba(rgba, (97, 13))
        self.assertGreaterEqual(out.min(), 0.0)
        self.assertLessEqual(out.max(), 1.0)


# ----------------------------------------------------------------------------------------------------------------
# 9-slice checks
# ----------------------------------------------------------------------------------------------------------------

class FrameCheckTests(unittest.TestCase):
    def test_the_placeholder_frames_have_no_errors(self):
        for slot, piece in ac.frame_pieces(TABLETOP).items():
            for variant in ("light", "dark"):
                check = ac.check_frame(placeholder(slot, variant), piece.insets, piece.edges, piece.center)
                self.assertEqual(check.errors, [], f"{slot} {variant}")

    def test_an_empty_corner_is_an_error(self):
        button = placeholder("button")
        button[:28, :28] = 0.0
        check = ac.check_frame(button, (28, 28, 28, 28))
        self.assertTrue(any("top-left corner" in e for e in check.errors), check.errors)

    def test_insets_that_leave_no_centre_are_an_error(self):
        check = ac.check_frame(placeholder("button"), (96, 28, 96, 28))
        self.assertTrue(any("leave no center" in e for e in check.errors))

    def test_an_ornament_on_a_stretched_edge_is_a_warning(self):
        panel = placeholder("panel")
        panel[4:36, 110:146, :3] = (0.9, 0.8, 0.1)       # a brass ornament in the middle of the top edge
        check = ac.check_frame(panel, (40, 40, 40, 40))
        self.assertTrue(any("top edge changes along its length" in w for w in check.warnings), check.warnings)

    def test_smooth_shading_along_an_edge_stretches_cleanly(self):
        panel = placeholder("panel")
        shade = np.linspace(1.15, 0.7, 176)[:, None, None]  # lit from above, as a painted rim is
        panel[40:216, :40, :3] = np.clip(panel[40:216, :40, :3] * shade, 0, 1)
        panel[40:216, 216:, :3] = np.clip(panel[40:216, 216:, :3] * shade, 0, 1)
        check = ac.check_frame(panel, (40, 40, 40, 40))
        self.assertFalse([w for w in check.warnings if "edge" in w], check.warnings)

    def test_a_textured_centre_is_a_warning_when_stretched(self):
        card = placeholder("card")
        noise = np.random.default_rng(5).random((188, 188, 3))
        card[34:222, 34:222, :3] = 0.5 + 0.3 * (noise - 0.5)
        check = ac.check_frame(card, (34, 34, 34, 34))
        self.assertTrue(any("center has texture" in w for w in check.warnings), check.warnings)

    def test_tiled_centres_need_ends_that_meet(self):
        card = placeholder("card")
        yy = np.arange(176)[:, None]
        seamless = 0.8 + 0.1 * np.sin(2 * np.pi * yy / 44)  # a period that divides the centre: tiles cleanly
        card[40:216, 40:216, :3] = seamless[..., None]
        clean = ac.check_frame(card, (40, 40, 40, 40), center="tile")
        self.assertFalse([w for w in clean.warnings if "center" in w], clean.warnings)
        card[40:216, 40:216, :3] = (0.9 - 0.2 * yy / 175)[..., None]   # a gradient: a seam every repeat
        seamed = ac.check_frame(card, (40, 40, 40, 40), center="tile")
        self.assertTrue(any("doesn't tile down" in w for w in seamed.warnings), seamed.warnings)


# ----------------------------------------------------------------------------------------------------------------
# Grades
# ----------------------------------------------------------------------------------------------------------------

class SeamlessTests(unittest.TestCase):
    """A tiled piece whose ends differ shows a seam every repeat; spreading the difference along the piece makes it
    meet itself, while the corners, the stretched pieces and the look of the piece stay as they were."""

    @staticmethod
    def drifting_frame() -> np.ndarray:
        """A 96 x 96 frame, insets 16: opaque, with a top edge and a center that brighten steadily across."""
        frame = np.ones((96, 96, 4))
        frame[..., :3] = 0.4
        ramp = np.linspace(0.2, 0.8, 64)
        frame[:16, 16:80, :3] = ramp[None, :, None]
        frame[16:80, 16:80, :3] = ramp[None, :, None]
        frame[16:80, 16:80, 1] = np.linspace(0.3, 0.7, 64)[:, None]
        return frame

    def test_a_tiled_piece_with_drifting_ends_is_made_to_meet_itself(self):
        frame = self.drifting_frame()
        before = ac.check_frame(frame, (16, 16, 16, 16), "tile", "tile")
        self.assertTrue(any("top edge doesn't tile" in w for w in before.warnings), before.warnings)
        self.assertTrue(any("center doesn't tile across" in w for w in before.warnings), before.warnings)
        self.assertTrue(any("center doesn't tile down" in w for w in before.warnings), before.warnings)

        fixed = ac.seamless_tiles(frame, (16, 16, 16, 16), "tile", "tile")

        after = ac.check_frame(fixed, (16, 16, 16, 16), "tile", "tile")
        self.assertFalse([w for w in after.warnings if "tile" in w], after.warnings)
        np.testing.assert_array_equal(fixed[:16, :16], frame[:16, :16], "the corners are untouched")
        self.assertLess(np.abs(fixed - frame).max(), 0.61, "no slice moves by more than the ends' difference")

    def test_stretched_pieces_are_left_alone(self):
        frame = self.drifting_frame()
        np.testing.assert_array_equal(ac.seamless_tiles(frame, (16, 16, 16, 16)), frame)


class GradeTests(unittest.TestCase):
    def test_lamplight_lowers_exposure_warms_highlights_deepens_shadows_and_keeps_alpha(self):
        grey = np.linspace(0.02, 1.0, 256)
        rgba = np.dstack([np.tile(grey, (8, 1))] * 3 + [np.tile(np.linspace(0, 1, 256), (8, 1))])
        graded = ac.apply_grade(rgba, ac.find_grade("lamplight"))
        np.testing.assert_array_equal(graded[..., 3], rgba[..., 3])
        linear_in = ac.srgb_to_linear(rgba[0, :, 0])
        linear_out = ac.srgb_to_linear(graded[0, :, :3]) @ ac.LUMA
        self.assertTrue((linear_out < linear_in).all())                        # lower exposure
        highlight = graded[0, -1, :3]
        self.assertGreater(highlight[0], highlight[2])                         # warmer: red over blue
        ratio = linear_out / linear_in
        self.assertLess(ratio[5], ratio[200])                                  # shadows pulled down further
        again = ac.apply_grade(rgba, ac.find_grade("lamplight"))
        np.testing.assert_array_equal(ac.to_rgba8(graded), ac.to_rgba8(again))

    def test_an_unknown_grade_is_named(self):
        with self.assertRaisesRegex(ac.ArtError, "no grade named 'noon'"):
            ac.find_grade("noon")

    def test_a_ceiling_tames_only_the_brightest_pixels(self):
        grade = ac.find_grade("plank-even")
        self.assertIsNotNone(grade.ceiling)
        plain = ac.Grade(**{**grade.__dict__, "ceiling": None})
        grey = np.linspace(0.02, 1.0, 256)
        rgb = np.dstack([np.tile(grey, (4, 1))] * 3)
        capped, uncapped = ac.apply_grade(rgb, grade), ac.apply_grade(rgb, plain)
        level = ac.srgb_to_linear(uncapped[0]) @ ac.LUMA
        below, above = level < grade.ceiling - 1e-6, level > grade.ceiling + 0.01
        np.testing.assert_allclose(capped[0][below], uncapped[0][below])
        self.assertTrue((ac.srgb_to_linear(capped[0][above]) @ ac.LUMA < level[above]).all())

    def test_an_interior_grade_evens_the_inside_and_leaves_the_rim(self):
        rgba = np.zeros((64, 96, 4))
        rgba[..., :3] = np.linspace(0.3, 1.0, 96)[None, :, None]
        rgba[..., 3] = 1.0
        graded = ac.grade_interior(rgba, ac.find_grade("felt-even"), 12)
        rim = np.ones((64, 96), dtype=bool)
        rim[9:-9, 9:-9] = False                         # 12 px in, less the mask's 2 px feather and its first step
        np.testing.assert_array_equal(graded[rim], rgba[rim])
        inside = graded[20:-20, 20:-20, :3]
        self.assertLess(np.ptp(inside), np.ptp(rgba[20:-20, 20:-20, :3]), "the inside is evener")
        np.testing.assert_array_equal(graded[..., 3], rgba[..., 3])


# ----------------------------------------------------------------------------------------------------------------
# Depth maps
# ----------------------------------------------------------------------------------------------------------------

class DepthTests(unittest.TestCase):
    def test_the_model_input_follows_the_preprocessor(self):
        self.assertEqual(depth.model_input_size(1536, 1024), (784, 518))
        self.assertEqual(depth.model_input_size(3840, 2560), (784, 518))
        self.assertEqual(depth.model_input_size(1024, 1536), (518, 784))
        batch = depth.preprocess(Image.new("RGB", (1536, 1024), (124, 116, 104)))
        self.assertEqual(batch.shape, (1, 3, 518, 784))
        self.assertEqual(batch.dtype, np.float32)
        self.assertLess(np.abs(batch).max(), 0.01)                             # the ImageNet mean centres to 0

    def test_near_is_white_and_far_is_black(self):
        inverse_depth = np.tile(np.linspace(0.5, 9.0, 518)[:, None], (1, 784))   # larger is nearer: the bottom
        normalised, _, _ = depth.normalise(inverse_depth, (1, 99))
        image = depth.ship_map(normalised, (768, 512), 3)
        self.assertEqual((image.mode, image.size), ("L", (768, 512)))
        values = np.asarray(image)
        self.assertGreater(values[-20:].mean(), 240)
        self.assertLess(values[:20].mean(), 15)

    def test_a_few_stray_pixels_do_not_flatten_the_map(self):
        inverse_depth = np.tile(np.linspace(1.0, 2.0, 100)[:, None], (1, 150))
        inverse_depth[0, :3] = 500.0
        normalised, _, high = depth.normalise(inverse_depth, (1, 99))
        self.assertLess(high, 3.0)
        self.assertGreater(normalised[50].mean(), 0.3)

    def test_a_flat_estimate_is_refused(self):
        with self.assertRaisesRegex(ac.ArtError, "flat"):
            depth.normalise(np.ones((10, 15)), (1, 99))


# ----------------------------------------------------------------------------------------------------------------
# Upscaling (everything but the GPU program, whose download is blocked)
# ----------------------------------------------------------------------------------------------------------------

class UpscaleTests(unittest.TestCase):
    LOG = ("[0 Intel(R) Iris(R) Xe Graphics]  queueC=1[1]  queueG=0[1]  queueT=2[1]\n"
           "[0 Intel(R) Iris(R) Xe Graphics]  bugsbn1=0  bugbilz=0  bugcopc=0  bugihfa=0\n"
           "[0 Intel(R) Iris(R) Xe Graphics]  fp16-p/s/a=1/1/1  int8-p/s/a=1/1/1\n")

    def test_the_vulkan_device_is_read_from_the_programs_log(self):
        self.assertEqual(upscale.parse_devices(self.LOG), ["0: Intel(R) Iris(R) Xe Graphics"])

    def test_no_vulkan_device_is_reported_plainly(self):
        fake = [sys.executable, "-I", "-c", "import sys; sys.stderr.write('invalid gpu device\\n'); sys.exit(255)"]
        with self.assertRaisesRegex(upscale.NoVulkanDevice, "no CPU mode"):
            upscale.run_engine(fake)

    def test_a_run_reports_the_device_it_used(self):
        fake = [sys.executable, "-I", "-c", f"import sys; sys.stderr.write({self.LOG!r})"]
        self.assertEqual(upscale.run_engine(fake).devices, ["0: Intel(R) Iris(R) Xe Graphics"])

    def test_the_program_is_called_with_the_pinned_model(self):
        command = upscale.engine_command(Path("x/realesrgan-ncnn-vulkan.exe"), Path("x/models"), "realesrgan-x4plus",
                                         4, Path("in.png"), Path("out.png"), "0", 0)
        self.assertEqual(command[1:], ["-i", "in.png", "-o", "out.png", "-n", "realesrgan-x4plus", "-s", "4", "-m",
                                       str(Path("x/models")), "-t", "0", "-f", "png", "-g", "0"])

    def test_the_master_and_the_shipped_sizes_are_written_from_the_enlarged_scene(self):
        enlarged = Image.fromarray((np.random.default_rng(6).random((800, 1200, 3)) * 255).astype(np.uint8))
        with tempfile.TemporaryDirectory() as temp:
            out = Path(temp)
            written = upscale.write_sizes(enlarged, "ab" * 32, out / "master.png", (960, 640),
                                          [(out / "ship.png", (480, 320)), (out / "small.png", (300, 200))])
            for name, size in (("master.png", (960, 640)), ("ship.png", (480, 320)), ("small.png", (300, 200))):
                with Image.open(out / name) as image:
                    self.assertEqual((image.mode, image.size), ("RGB", size))
                    self.assertIn("sha256:" + "ab" * 32, image.info["Comment"])
            self.assertEqual(len(written["ship"]), 2)

    def test_a_master_must_be_three_by_two(self):
        with self.assertRaisesRegex(ac.ArtError, "3:2"):
            upscale.check_master_shape(1774, 887, "a scene")
        upscale.check_master_shape(1536, 1024, "a scene")


# ----------------------------------------------------------------------------------------------------------------
# Downloads
# ----------------------------------------------------------------------------------------------------------------

class FetchToolsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    def tearDown(self):
        self.temp.cleanup()

    def entry(self, **changes) -> fetch_tools.Download:
        fields = dict(name="thing", kind="archive", version="1", folder="thing-1", file="thing.zip",
                      url="https://example.invalid/thing.zip", size=1, sha256="0" * 64, magic="zip",
                      license="MIT", license_url="https://example.invalid/LICENSE", approved=True)
        fields.update(changes)
        return fetch_tools.Download(**fields)

    def zip_file(self, members: dict[str, bytes]) -> Path:
        path = self.root / "thing.zip"
        with zipfile.ZipFile(path, "w") as archive:
            for name, data in members.items():
                archive.writestr(name, data)
        return path

    def test_an_unapproved_entry_is_never_downloaded(self):
        with self.assertRaisesRegex(fetch_tools.FetchError, "not approved"):
            fetch_tools.ensure(self.entry(approved=False, blocked="the owner decides"))

    def test_an_unpinned_entry_is_refused(self):
        with self.assertRaisesRegex(fetch_tools.FetchError, "no pinned SHA-256"):
            fetch_tools.ensure(self.entry(sha256=None))

    def test_a_file_must_match_its_size_hash_and_magic_and_open(self):
        path = self.zip_file({"a.txt": b"hello"})
        data = path.read_bytes()
        good = self.entry(size=len(data), sha256=hashlib.sha256(data).hexdigest())
        fetch_tools.check_file(path, good)
        for bad, message in ((self.entry(size=len(data) + 1, sha256=good.sha256), "bytes"),
                             (self.entry(size=len(data), sha256="1" * 64), "SHA-256"),
                             (self.entry(size=len(data), sha256=good.sha256, magic="onnx"), "not a onnx file")):
            with self.assertRaisesRegex(fetch_tools.FetchError, message):
                fetch_tools.check_file(path, bad)
        broken = bytearray(data)
        broken[data.index(b"hello")] ^= 0xFF            # corrupt the stored member: its CRC no longer matches
        path.write_bytes(bytes(broken))
        with self.assertRaisesRegex(fetch_tools.FetchError, "CRC"):
            fetch_tools.check_file(path, self.entry(size=len(broken), sha256=hashlib.sha256(broken).hexdigest()))

    def test_the_cache_stays_out_of_the_repository_and_downloads(self):
        with self.assertRaisesRegex(fetch_tools.FetchError, "inside the repository"):
            fetch_tools.refuse_unsafe(fetch_tools.REPO / "cache", "The tool cache")
        with self.assertRaisesRegex(fetch_tools.FetchError, "Downloads folder"):
            fetch_tools.refuse_unsafe(Path.home() / "Downloads" / "cache", "The tool cache")
        self.assertEqual(fetch_tools.refuse_unsafe(self.root, "The tool cache"), self.root.resolve())

    def test_archives_extract_into_a_new_folder_and_refuse_unsafe_paths(self):
        names = fetch_tools.safe_extract(self.zip_file({"bin/tool.exe": b"x", "models/m.bin": b"y"}), self.root / "x")
        self.assertEqual(names, ["bin/tool.exe", "models/m.bin"])
        with self.assertRaisesRegex(fetch_tools.FetchError, "already exists"):
            fetch_tools.safe_extract(self.root / "thing.zip", self.root / "x")
        for evil in ("../evil.txt", "/abs.txt", "C:/drive.txt", "a/../../evil.txt"):
            with self.subTest(evil=evil), self.assertRaisesRegex(fetch_tools.FetchError, "unsafe path"):
                fetch_tools.safe_extract(self.zip_file({evil: b"x"}), self.root / f"y{len(evil)}")

    def test_an_extracted_folder_must_hold_exactly_the_pinned_files(self):
        folder = self.root / "x"
        fetch_tools.safe_extract(self.zip_file({"tool.exe": b"x"}), folder)
        pinned = {"tool.exe": hashlib.sha256(b"x").hexdigest()}
        fetch_tools.verify_extracted(folder, self.entry(files=pinned))
        (folder / "planted.dll").write_bytes(b"evil")
        with self.assertRaisesRegex(fetch_tools.FetchError, "planted.dll"):
            fetch_tools.verify_extracted(folder, self.entry(files=pinned))

    def test_every_approved_lock_entry_is_pinned(self):
        for entry in fetch_tools.read_lock():
            if entry.approved:
                self.assertTrue(entry.pinned, entry.name)
                self.assertRegex(entry.sha256, r"^[0-9a-f]{64}$")
            else:
                self.assertTrue(entry.blocked, f"{entry.name} is not approved but gives no reason")


# ----------------------------------------------------------------------------------------------------------------
# Look validation
# ----------------------------------------------------------------------------------------------------------------

def shipped_looks() -> list[Path]:
    return sorted(folder for folder in ac.LOOKS_DIR.iterdir() if (folder / "look.json").is_file())


def edit_look(folder: Path, edit) -> None:
    look = json.loads((folder / "look.json").read_text(encoding="utf-8"))
    edit(look)
    (folder / "look.json").write_text(json.dumps(look), encoding="utf-8")


class LookValidatorTests(unittest.TestCase):
    def test_the_shipped_looks_pass(self):
        looks = shipped_looks()
        self.assertEqual(len(looks), 25, "the menu look, twelve worlds and twelve scapes")
        for look in looks:
            self.assertEqual(ac.validate_look(look), [], look.name)

    def test_a_broken_look_lists_every_problem_naming_the_look_and_the_piece(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "tabletop"
            shutil.copytree(TABLETOP, folder)
            (folder / "frames" / "plaque-dark.png").unlink()
            look = json.loads((folder / "look.json").read_text(encoding="utf-8"))
            look["frames"]["button"]["insets"] = [96, 28, 96, 28]
            look["colors"]["light"]["Glitter"] = "#FFFFFF"
            look["scene"]["parallax"] = 0.5
            (folder / "look.json").write_text(json.dumps(look), encoding="utf-8")
            problems = ac.validate_look(folder)
        self.assertEqual(len(problems), 4, problems)
        self.assertTrue(all(p.startswith("Look 'tabletop' ") for p in problems))
        for text in ("missing the file 'frames/plaque-dark.png'", "frame 'button' insets", "unknown color token "
                     "'Glitter'", "'parallax' 0.5"):
            self.assertTrue(any(text in p for p in problems), text)

    def test_a_broken_title_lists_every_problem_piece_by_piece(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "tabletop"
            shutil.copytree(TABLETOP, folder)
            look = json.loads((folder / "look.json").read_text(encoding="utf-8"))
            title = look["title"]
            title["spots"][1]["world"] = title["spots"][0]["world"]
            title["spots"][2]["pin"] = ["left", "right"]
            title["spots"][3]["motion"] = "spin"
            title["spots"][4]["effect"] = "title.confetti"
            next(c for c in title["creatures"] if c["name"] == "sloth")["letter"]["text"] = "ABC"
            title["logo"]["box"][2] *= 2
            (folder / "title" / "dragon-dark.png").unlink()
            (folder / "look.json").write_text(json.dumps(look), encoding="utf-8")
            problems = ac.validate_look(folder)
        for text in ("has two title spots for the world 'verdant-meadow'",
                     "pins its title spot 'ember-caldera' to two opposite edges",
                     "moves by 'spin'", "plays the effect 'title.confetti', which does not exist",
                     "letter 'ABC'; a tile shows one or two characters",
                     "doesn't have its 1856 x 300 box's shape", "title/dragon-dark.png"):
            self.assertTrue(any(text in p for p in problems), (text, problems))
        self.assertTrue(all(p.startswith("Look 'tabletop' ") for p in problems))

    def test_a_title_on_a_scape_is_refused(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "casual-cafe"
            shutil.copytree(ac.LOOKS_DIR / "casual-cafe", folder)
            look = json.loads((folder / "look.json").read_text(encoding="utf-8"))
            look["title"] = json.loads((TABLETOP / "look.json").read_text(encoding="utf-8"))["title"]
            (folder / "look.json").write_text(json.dumps(look), encoding="utf-8")
            problems = ac.validate_look(folder)
        self.assertIn("Look 'casual-cafe' has a title, but it is a scape look; only the menu look dresses the title "
                      "screen.", problems)

    def test_the_look_formats_additions_are_named_piece_by_piece(self):
        """The trophy stage, the thumbnail, the particle sheet and its emitters, the celebration and the trail colors,
        each named with the look and the piece, as the game's reader names them."""
        def break_it(look: dict) -> None:
            del look["scene"]["rooms"]["trophy"]
            look["scene"]["thumbnail"] = "frames/panel-light.png"
            look["particles"]["columns"] = 3
            emitters = look["particles"]["emitters"]
            emitters[0]["frames"] = []
            emitters[1]["frames"] = [9, [1, 2, 3]]
            emitters[2]["motion"] = "spin"
            emitters[3]["rate"] = 0
            look["celebration"] = {"colourway": "silver", "glow": 1.5}
            del look["colors"]["light"]["TrailCore"]
            look["colors"]["light"]["TrailBody"] = "icy cyan"
            look["season"] = "carnival"

        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "verdant-meadow"
            shutil.copytree(ac.LOOKS_DIR / "verdant-meadow", folder)
            edit_look(folder, break_it)
            problems = ac.validate_look(folder)
        expected = [
            "is a world look but has no trophy stage (a 'trophy' room scene).",
            "has a 256 x 256 thumbnail; a thumbnail has its scene's 3:2 shape.",
            "has a 512 x 256 particle sheet, which doesn't divide into its 3 x 2 frames.",
            "has a particle emitter 1 with no frames.",
            "has a particle emitter 2 frame '9', outside its sheet's 6 frames (counted from 1).",
            "has a particle emitter 2 frame pair of 3 frames; a pair is two frames that alternate.",
            "has a particle emitter 3 that moves by 'spin'; a motion is fall, rise, drift, flutter, twinkle, rain, shoot.",
            "has a particle emitter 4 rate of '0';",
            "has the celebration colourway 'silver'; a colourway is crimson, gold.",
            "has a celebration glow of '1.5'; the glow's opacity is a number from 0 to 1.",
            "sets the color token 'TrailBody' (light) to 'icy cyan'",
            "sets only some of the trail colors in its light colors",
            "is a world look, so it cannot have a season; only scapes are seasonal.",
        ]
        for text in expected:
            self.assertTrue(any(text in p for p in problems), (text, problems))
        self.assertTrue(all(p.startswith("Look 'verdant-meadow' ") for p in problems))

    def test_a_frames_padding_is_whole_pixels_within_its_insets(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "verdant-meadow"
            shutil.copytree(ac.LOOKS_DIR / folder.name, folder)

            def pad(look: dict) -> None:
                look["frames"]["card"]["padding"] = [20, 99, 20, 20]
                look["frames"]["button"]["padding"] = [6, 6.5, 6, -1]
                look["frames"]["panel"]["padding"] = [6, 6]
                look["frames"]["plaque"]["narrowPadding"] = [999, 6, 6, 6]

            edit_look(folder, pad)
            problems = ac.validate_look(folder)
        insets = ", ".join(str(v) for v in json.loads((ac.LOOKS_DIR / "verdant-meadow" / "look.json").read_text(
            encoding="utf-8"))["frames"]["card"]["insets"])
        for text in (f"has frame 'card' padding (20, 99, 20, 20) beyond its insets ({insets})",
                     "has frame 'button' padding that is not whole, non-negative pixel counts.",
                     "needs 'padding' as 4 numbers.", "has frame 'plaque' narrow padding (999, 6, 6, 6) beyond its insets"):
            self.assertTrue(any(text in p for p in problems), (text, problems))

    def test_a_look_has_an_ambient_preset_or_particles_of_its_own(self):
        with tempfile.TemporaryDirectory() as temp:
            both, neither = Path(temp) / "verdant-meadow", Path(temp) / "glacier-peaks"
            shutil.copytree(ac.LOOKS_DIR / both.name, both)
            shutil.copytree(ac.LOOKS_DIR / neither.name, neither)
            edit_look(both, lambda look: look.update(ambient="ambient.dust-motes"))
            edit_look(neither, lambda look: look.pop("particles"))
            self.assertIn("Look 'verdant-meadow' names an ambient preset and has particles of its own; a look has one or "
                          "the other.", ac.validate_look(both))
            self.assertIn("Look 'glacier-peaks' needs 'ambient' (an ambient preset) or 'particles' (a particle sheet of "
                          "its own).", ac.validate_look(neither))

    def test_seasons_are_named_and_a_seasonal_scape_is_no_default(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "seasonal-marigold-night"
            shutil.copytree(ac.LOOKS_DIR / folder.name, folder)
            edit_look(folder, lambda look: look.update(defaultFor=["Casual"]))
            self.assertIn("Look 'seasonal-marigold-night' is a seasonal scape, so it is no play style's default; its "
                          "season decides when it is.", ac.validate_look(folder))
            edit_look(folder, lambda look: look.update(defaultFor=[], season="halloween"))
            self.assertIn("Look 'seasonal-marigold-night' has the season 'halloween'; a season is carnival, "
                          "marigoldNight.", ac.validate_look(folder))

    def test_a_world_or_scape_needs_its_trophy_stage_thumbnail_and_celebration(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "casual-cafe"
            shutil.copytree(ac.LOOKS_DIR / folder.name, folder)

            def strip(look: dict) -> None:
                look["scene"].pop("thumbnail")
                look.pop("celebration")
                look["scene"]["rooms"]["trophy"]["image"] = "frames/panel-light.png"

            edit_look(folder, strip)
            problems = ac.validate_look(folder)
        for text in ("is a scape look but has no thumbnail for the scape picker.",
                     "is a scape look but has no celebration settings.",
                     "has a 256 x 256 trophy scene; a scene master is 3:2."):
            self.assertTrue(any(text in p for p in problems), (text, problems))


# ----------------------------------------------------------------------------------------------------------------
# The token check
# ----------------------------------------------------------------------------------------------------------------

class TokenCheckTests(unittest.TestCase):
    def test_every_shipped_world_and_scape_passes_the_token_check(self):
        for look in shipped_looks():
            if look.name != "tabletop":
                self.assertEqual(tokens.token_problems(look), [], look.name)

    def test_a_token_below_4_5_on_a_face_it_is_drawn_on_is_named(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "verdant-meadow"
            shutil.copytree(ac.LOOKS_DIR / folder.name, folder)
            edit_look(folder, lambda look: look["colors"]["light"].update(TextMuted="#A8A8A8", OnPanel="#3A5A30"))
            problems = tokens.token_problems(folder)
            code, output = quiet(tokens.main, [str(folder), "--suggest"])
        self.assertTrue(any(p.startswith("verdant-meadow light: TextMuted #A8A8A8 on card FAILS") for p in problems),
                        problems)
        self.assertTrue(any(p.startswith("verdant-meadow light: OnPanel #3A5A30 on panel FAILS") for p in problems),
                        problems)
        self.assertEqual(code, 1)
        self.assertIn("suggest: verdant-meadow light TextMuted #A8A8A8 -> #", output)

    def test_the_text_drawn_on_chips_and_keys_reads_on_their_surfaces(self):
        """A look that sets the surfaces the slot counts, key caps and Cipher keys sit on is measured on them."""
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "verdant-meadow"
            shutil.copytree(ac.LOOKS_DIR / folder.name, folder)
            edit_look(folder, lambda look: look["colors"]["light"].update(Surface="#3A3A3A", SurfaceMuted="#F4F1E8"))
            problems = tokens.token_problems(folder)
        self.assertTrue(any(p.startswith("verdant-meadow light: TextStrong") and "on Surface FAILS" in p
                            for p in problems), f"the dark text on a dark Surface is named: {problems}")
        self.assertFalse(any("on SurfaceMuted" in p for p in problems), problems)

    def test_a_suggestion_reaches_4_5_on_every_face_it_is_drawn_on(self):
        _, faces = tokens.check_look(ac.LOOKS_DIR / "verdant-meadow")
        grey = tokens.parse_color("#A8A8A8")
        pixels = faces[("light", "TextMuted")]
        better = tokens.suggest(grey, pixels)
        self.assertIsNotNone(better)
        for face in pixels:
            self.assertGreaterEqual(np.percentile(tokens.ratios(better, face), 2), tokens.AA)

    def test_contrast_follows_wcag(self):
        black, white = np.array([0.0, 0.0, 0.0]), np.array([1.0, 1.0, 1.0])
        self.assertAlmostEqual(float(tokens.contrast(black, white)), 21.0, places=5)
        self.assertAlmostEqual(float(tokens.contrast(white, white)), 1.0, places=5)
        self.assertEqual(tokens.format_color(tokens.parse_color("#80112233")), "#80112233")


# ----------------------------------------------------------------------------------------------------------------
# A frame's padding
# ----------------------------------------------------------------------------------------------------------------

class PaddingTests(unittest.TestCase):
    """128 x 128 frames of 2x art cut 32 px in, with dark text on a cream face: a dark rim 8 px deep, and what each test
    adds to it."""

    INK = [tokens.parse_color("#2B1A0C")]
    CREAM, BROWN = (0.95, 0.92, 0.85), (0.30, 0.20, 0.10)

    def frame(self) -> np.ndarray:
        art = np.ones((128, 128, 4))
        art[..., :3] = self.BROWN
        art[8:120, 8:120, :3] = self.CREAM
        return art

    def test_the_rim_an_inner_line_and_a_corner_ornament_set_the_padding(self):
        art = self.frame()
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 12, 12, 12],
                         "the rim's 8 px and the ring's 2 px on screen")
        # An inner line 10 px inside the rim, past a gap wider than the face's first 4 px on screen, is the rim's.
        art[18:20, 8:120, :3] = self.BROWN
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 24, 12, 12])
        # An ornament in the top-left corner, joined to the rim, reaching 24 px across and 30 px down: past the inner
        # line it takes 16 px across or 10 px down, and is cleared across; drawn narrow, it is cleared downwards.
        art[8:30, 8:24, :3] = self.BROWN
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [28, 24, 12, 12])
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK, narrow=True), [12, 32, 12, 12],
                         "30 px and the ring, capped at the inset")
        # A speck on the face, apart from the rim, is the color check's business.
        art = self.frame()
        art[22:24, 22:24, :3] = self.BROWN
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 12, 12, 12])

    def test_a_clearing_downwards_is_taken_when_it_is_less_than_half_the_step_across(self):
        art = self.frame()
        art[8:12, 8:30, :3] = self.BROWN    # a flourish along the top: 4 px down, 22 px across
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 16, 12, 12])
        art = self.frame()
        art[8:30, 8:12, :3] = self.BROWN    # one down the side: 4 px across, 22 px down, cleared across even narrow
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK, narrow=True), [16, 12, 12, 12])

    def test_ruled_lines_are_the_faces_and_say_nothing_about_the_rim(self):
        art = self.frame()
        for row in range(20, 106, 12):
            art[row:row + 2, 8:120, :3] = (0.45, 0.35, 0.25)
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 12, 12, 12])
        # Control: the same lines on the border alone are the rim's.
        art = self.frame()
        art[20:22, 8:120, :3] = (0.45, 0.35, 0.25)
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK), [12, 26, 12, 12])

    def test_art_the_scene_shows_through_is_in_the_way(self):
        art = self.frame()
        art[:, :8, 3] = 0.5
        art[:, :8, :3] = self.CREAM
        self.assertEqual(padding.measure(art, (32, 32, 32, 32), 2, self.INK)[0], 12)

    def test_the_largest_padding_of_the_variants_is_kept(self):
        thin, thick = self.frame(), self.frame()
        thick[8:16, :, :3] = self.BROWN
        self.assertEqual(padding.frame_padding([(thin, self.INK), (thick, self.INK)], (32, 32, 32, 32), 2),
                         [12, 20, 12, 12])
        self.assertEqual(padding.frame_padding([(thin, self.INK), (thick, self.INK)], (32, 32, 32, 32), 2, narrow=True),
                         [12, 20, 12, 12])
        with self.assertRaises(ac.ArtError):
            padding.frame_padding([(thin, [])], (32, 32, 32, 32), 2)

    def test_every_shipped_world_and_scape_ships_its_measured_padding(self):
        for look in shipped_looks():
            if look.name == "tabletop":
                continue
            frames = json.loads((look / "look.json").read_text(encoding="utf-8"))["frames"]
            for slot, (standard, narrow) in padding.look_padding(look).items():
                self.assertEqual(frames[slot].get("padding"), standard, f"{look.name} {slot}")
                self.assertEqual(frames[slot].get("narrowPadding"), narrow, f"{look.name} {slot} drawn narrow")


# ----------------------------------------------------------------------------------------------------------------
# Building a look from a manifest
# ----------------------------------------------------------------------------------------------------------------

class BuildLookTests(unittest.TestCase):
    """Builds the tabletop look from raw images made out of its own frames: each frame enlarged 3x and put on a larger
    canvas, as a generator delivers them, one on a flat white background and one with a 253/255 body. Its scenes ship
    as JPEG, and its title is laid out as the shipped one, from generated sprites: each 1.6 times its box on a
    transparent canvas, the logo shipped at twice its box, the ember stone's dark sprite graded with its glow kept, and
    the arcade's dark sprite painted separately (with a faint halo) and cut like its light one."""

    SPRITE_SCALE = 1.6

    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        root = Path(cls.temp.name)
        cls.raw, cls.looks = root / "raw", root / "Looks"
        cls.raw.mkdir()
        manifest = build_look.init_manifest(TABLETOP)
        for slot, frame in manifest["frames"].items():
            frame["image"]["light"] = cls.make_raw(slot, None)
            for state, entries in frame.get("states", {}).items():
                entries["light"] = cls.make_raw(slot, state)
        yy, xx = np.mgrid[0:1200, 0:1800]
        scene = np.dstack([0.3 + 0.5 * xx / 1799, 0.2 + 0.4 * yy / 1199, 0.25 + 0.2 * np.sin(xx / 90.0)])
        Image.fromarray(np.round(scene * 255).astype(np.uint8)).save(cls.raw / "scene-light.png")
        Image.fromarray(np.round(scene[:1024, :1536, ::-1] * 255).astype(np.uint8)).save(cls.raw / "statistics.png")
        far_to_near = np.round(np.tile(np.linspace(0, 1, 518)[:, None], (1, 784)) * 65535).astype(np.uint16)
        Image.fromarray(far_to_near).save(cls.raw / "depth-raw.png")
        scene_json = manifest["scene"]
        scene_json["image"] = {"light": {"source": "raw/scene-light.png"}, "dark": {"from": "light", "grade": "lamplight"}}
        scene_json["depth"]["light"] = {"source": "raw/depth-raw.png", "blur": 3}
        scene_json["rooms"] = {"statistics": {"image": {"light": {"source": "raw/statistics.png"},
                                                        "dark": {"from": "light", "grade": "lamplight"}},
                                              "depth": {"light": {"source": "raw/depth-raw.png"}, "dark": {"from": "light"}}}}
        title = manifest["title"]
        title["logo"]["shipScale"] = 2.0
        for name, sprite in cls.sprites(title):
            sprite["image"]["light"] = {"source": f"raw/title-{name}.png"}
            sprite["bbox"] = cls.make_sprite(name, sprite["box"], glow=name == "ember-caldera-prop")
        ember = cls.spot(title, "ember-caldera")["prop"]
        ember["image"]["dark"] = {"from": "light", "grade": "lamplight-props", "keepGlow": True}
        neon = cls.spot(title, "neon-arcade")["prop"]
        cls.make_sprite("neon-arcade-prop-dark", neon["box"], halo=True)
        neon["image"]["dark"] = {"source": "raw/title-neon-arcade-prop-dark.png", "cropLike": "light"}
        cls.manifest_path = root / "manifest.json"
        cls.manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
        cls.code, cls.output = quiet(build_look.main, [str(cls.manifest_path), "--out", str(cls.looks)])
        cls.built = cls.looks / "tabletop"

    @staticmethod
    def sprites(title: dict):
        """Every sprite of a title manifest, with the file name the build gives it."""
        yield "logo", title["logo"]
        for spot in title["spots"]:
            yield f"{spot['world']}-prop", spot["prop"]
            yield f"{spot['world']}-standin", spot["standIn"]
        for creature in title["creatures"]:
            yield creature["name"], creature

    @staticmethod
    def spot(title: dict, world: str) -> dict:
        return next(spot for spot in title["spots"] if spot["world"] == world)

    @classmethod
    def make_sprite(cls, name: str, box: list, glow: bool = False, halo: bool = False) -> list[int]:
        """A generated sprite for a layout box: the art 1.6 times the box (a lit green block, or half glowing lava) on a
        transparent canvas with a 30-pixel margin; with a faint halo above it when asked. Returns its visible box."""
        w, h = round(box[2] * cls.SPRITE_SCALE), round(box[3] * cls.SPRITE_SCALE)
        art = np.ones((h, w, 4))
        art[..., 0], art[..., 2] = 0.3, 0.25
        art[..., 1] = 0.5 + 0.3 * np.linspace(0, 1, w)[None, :]
        if glow:
            art[:, : w // 2, :3] = (1.0, 0.55, 0.08)
        canvas = on_canvas(art, w + 60, h + 60, 30, 30)
        if halo:
            canvas[12:24, 30:30 + w] = (0.85, 0.9, 1.0, 0.3)
        save(canvas, cls.raw / f"title-{name}.png")
        return [30, 30, 30 + w, 30 + h]

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    @classmethod
    def make_raw(cls, slot: str, state: str | None) -> dict:
        art = placeholder(slot, "light", state)
        h, w = art.shape[:2]
        big = ac.resize_rgba(art, (w * 3, h * 3))
        canvas = on_canvas(big, w * 3 + 80, h * 3 + 91, 37, 51)
        entry: dict[str, object] = {"source": f"raw/{slot}-{state or 'image'}.png"}
        if slot == "tray" and not state:
            canvas = over(canvas, (1.0, 1.0, 1.0))     # painted on white: needs keying
            entry["key"] = "auto"
        if slot == "button" and not state:
            canvas[..., 3] *= 253 / 255                 # the generator's near-opaque body
        save(canvas, cls.raw / f"{slot}-{state or 'image'}.png")
        return entry

    def copy_look(self, temp: str) -> Path:
        looks = Path(temp) / "Looks"
        shutil.copytree(self.built, looks / "tabletop")
        return looks

    def test_the_build_writes_a_complete_valid_look(self):
        self.assertEqual(self.code, 0, self.output)
        self.assertEqual(ac.validate_look(self.built), [])
        look = json.loads((self.built / "look.json").read_text(encoding="utf-8"))
        self.assertIs(look["placeholder"], False)
        self.assertEqual(list(look["frames"]), list(ac.look_format().slots))
        self.assertEqual(look["frames"]["buttonPrimary"]["states"]["pressed"]["dark"],
                         "frames/buttonPrimary-pressed-dark.png")
        self.assertEqual(look["scene"]["rooms"]["statistics"]["depth"]["light"], "scene/statistics-depth-light.png")
        self.assertEqual(look["scene"]["image"]["dark"], "scene/scene-dark.jpg")
        for name, mode, size in (("scene/scene-dark.jpg", "RGB", (1536, 1024)), ("scene/depth-dark.png", "L", (768, 512)),
                                 ("frames/tray-dark.png", "RGBA", (320, 320))):
            with Image.open(self.built / name) as image:
                self.assertEqual((image.mode, image.size), (mode, size), name)

    def test_scenes_ship_as_baseline_jpeg_with_full_colour_and_one_comment(self):
        for name in ("scene/scene-light.jpg", "scene/statistics-dark.jpg"):
            data = (self.built / name).read_bytes()
            self.assertEqual(data[:2], b"\xff\xd8", name)
            self.assertEqual(ac.jpeg_header(self.built / name)[:2], (1536, 1024), name)
            with Image.open(self.built / name) as image:
                self.assertEqual(image.info.get("progressive", 0), 0, name)
                self.assertEqual(image.layer[0][1:3], (1, 1), "no chroma subsampling")
                self.assertIn(b"Baffleword art", image.info["comment"])

    def test_the_title_sprites_are_cut_to_their_boxes_at_their_ship_scale(self):
        look = json.loads((self.built / "look.json").read_text(encoding="utf-8"))
        title = look["title"]
        self.assertEqual(title["logo"]["image"]["dark"], "title/logo-dark.png")
        self.assertEqual([spot["world"] for spot in title["spots"]], [spot["world"] for spot in
                                                                       json.loads((TABLETOP / "look.json").read_text(
                                                                           encoding="utf-8"))["title"]["spots"]])
        self.assertEqual(next(c for c in title["creatures"] if c["name"] == "sloth")["letter"]["text"], "B")
        manifest = json.loads(self.manifest_path.read_text(encoding="utf-8"))["title"]
        for name, sprite in self.sprites(manifest):
            scale = sprite.get("shipScale", 1.5)
            expected = (round(sprite["box"][2] * scale), round(sprite["box"][3] * scale))
            for variant in ("light", "dark"):
                with Image.open(self.built / "title" / f"{name}-{variant}.png") as image:
                    self.assertEqual((image.mode, image.size), ("RGBA", expected), f"{name} {variant}")
        prop = self.spot(title, "glacier-peaks")["prop"]
        self.assertAlmostEqual(prop["footprint"], prop["box"][2], delta=1, msg="a block stands on its whole width")

    def test_a_dark_sprite_graded_with_its_glow_kept_leaves_the_lava_and_darkens_the_rest(self):
        with Image.open(self.built / "title" / "ember-caldera-prop-light.png") as light, \
                Image.open(self.built / "title" / "ember-caldera-prop-dark.png") as dark:
            light, dark = np.asarray(light).astype(int), np.asarray(dark).astype(int)
        w = light.shape[1]
        lava, stone = (slice(4, -4), slice(4, w // 2 - 4)), (slice(4, -4), slice(w // 2 + 4, -4))
        self.assertLessEqual(np.abs(dark[lava] - light[lava]).max(), 2, "the glow is kept")
        self.assertLess(dark[stone][..., :3].mean(), light[stone][..., :3].mean() - 10, "the rest is in lamplight")

    def test_a_dark_sprite_cut_like_its_light_one_ignores_its_own_halo(self):
        with Image.open(self.built / "title" / "neon-arcade-prop-light.png") as light, \
                Image.open(self.built / "title" / "neon-arcade-prop-dark.png") as dark:
            self.assertEqual(dark.size, light.size)
            np.testing.assert_array_equal(np.asarray(dark)[..., 3], np.asarray(light)[..., 3])

    def test_a_sprite_that_is_not_the_one_the_layout_measured_is_refused(self):
        manifest = json.loads(self.manifest_path.read_text(encoding="utf-8"))
        manifest["sources"] = str(self.manifest_path.parent)
        self.spot(manifest["title"], "glacier-peaks")["prop"]["bbox"][0] += 10
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "manifest.json"
            path.write_text(json.dumps(manifest), encoding="utf-8")
            code, output = quiet(build_look.main, [str(path), "--out", str(Path(temp) / "Looks")])
            self.assertFalse((Path(temp) / "Looks").exists())
        self.assertEqual(code, 1)
        self.assertIn("title.spots.glacier-peaks.prop.image.light: the art's visible box is", output)

    def test_fitting_undoes_the_generators_scale_and_margin(self):
        for slot in ac.look_format().slots:
            with Image.open(self.built / "frames" / f"{slot}-light.png") as image:
                built = ac.premultiply(ac.rgba_array(image))
            difference = np.abs(built - ac.premultiply(placeholder(slot))).mean()
            self.assertLess(difference, 0.01, slot)

    def test_dark_frames_are_the_light_ones_in_lamplight(self):
        with Image.open(self.built / "frames" / "panel-light.png") as light, \
                Image.open(self.built / "frames" / "panel-dark.png") as dark:
            expected = fit_frame.grade_rgba8(np.asarray(light), "lamplight")
            np.testing.assert_array_equal(np.asarray(dark), expected)

    def test_check_passes_on_the_built_look(self):
        code, output = quiet(build_look.main, [str(self.manifest_path), "--out", str(self.looks), "--check"])
        self.assertEqual(code, 0, output)
        self.assertIn("0 differ", output)

    def test_check_names_a_changed_a_missing_and_an_extra_file(self):
        with tempfile.TemporaryDirectory() as temp:
            looks = self.copy_look(temp)
            target = looks / "tabletop"
            with Image.open(target / "frames" / "card-light.png") as image:
                pixels = np.asarray(image).copy()
            pixels[100, 100, 0] ^= 1
            Image.fromarray(pixels).save(target / "frames" / "card-light.png")
            (target / "scene" / "depth-dark.png").unlink()
            (target / "frames" / "notes.png").write_bytes((target / "frames" / "card-dark.png").read_bytes())
            code, output = quiet(build_look.main, [str(self.manifest_path), "--out", str(looks), "--check"])
        self.assertEqual(code, 1)
        self.assertIn("frames/card-light.png: differs", output)
        self.assertIn("scene/depth-dark.png: built from the manifest but missing", output)
        self.assertIn("frames/notes.png: in", output)

    def test_a_rebuild_replaces_stale_files_and_restores_the_look(self):
        with tempfile.TemporaryDirectory() as temp:
            looks = self.copy_look(temp)
            (looks / "tabletop" / "frames" / "stale.png").write_bytes(b"old")
            (looks / "tabletop" / "frames" / "card-light.png").write_bytes(b"broken")
            code, output = quiet(build_look.main, [str(self.manifest_path), "--out", str(looks)])
            self.assertEqual(code, 0, output)
            self.assertEqual(build_look.compare(looks / "tabletop", self.built), [])

    def test_manifest_problems_are_listed_together(self):
        manifest = json.loads(self.manifest_path.read_text(encoding="utf-8"))
        manifest["frames"]["card"]["image"]["light"] = {"source": None}
        manifest["frames"]["panel"]["image"]["light"]["sharpen"] = 2
        manifest["scene"]["depth"]["dark"] = {"from": "dusk"}
        manifest["frames"]["tileNormal"]["padding"] = "measured"
        manifest["frames"]["button"]["padding"] = [6, 6, 6]
        manifest["frames"]["plaque"]["padding"] = [6, 99, 6, 6]
        manifest["frames"]["listPanel"]["padding"] = "measured"
        manifest["frames"]["listPanel"]["narrowPadding"] = [6, 6, 6, 6]
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "manifest.json"
            path.write_text(json.dumps(manifest), encoding="utf-8")
            with self.assertRaises(ac.ArtError) as raised:
                build_look.Manifest(path)
        message = str(raised.exception)
        for text in ("frames.card.image.light: has no source file yet", "frames.panel.image.light.sharpen",
                     "scene.depth.dark: 'from' names another",
                     "frames.tileNormal.padding: is measured against the text drawn on a frame, and no text is drawn "
                     "on the tileNormal", "frames.button.padding: is \"measured\", or four whole pixel counts",
                     "frames.plaque.padding: [6, 99, 6, 6] reaches beyond the insets",
                     "frames.listPanel.narrowPadding: goes with a padding given in numbers"):
            self.assertIn(text, message)

    def test_a_source_that_does_not_match_its_pin_is_refused(self):
        manifest = json.loads(self.manifest_path.read_text(encoding="utf-8"))
        manifest["frames"]["card"]["image"]["light"]["sha256"] = "0" * 64
        manifest["sources"] = str(self.manifest_path.parent)
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "manifest.json"
            path.write_text(json.dumps(manifest), encoding="utf-8")
            code, output = quiet(build_look.main, [str(path), "--out", str(Path(temp) / "Looks")])
        self.assertEqual(code, 1)
        self.assertIn("frames.card.image.light", output)
        self.assertIn("the manifest pins " + "0" * 64, output)
        self.assertFalse((Path(temp) / "Looks").exists())

    def test_reports_never_go_into_the_looks_folder(self):
        with self.assertRaisesRegex(ac.ArtError, "ships with the game"):
            ac.outside_looks(ac.LOOKS_DIR / "tabletop" / "report.json", "--report")


class BuildWorldLookTests(unittest.TestCase):
    """Builds a world look from raws made out of Verdant Meadow's shipped pieces: its frames enlarged 3x on larger
    canvases (the primary button's pressed and focus art fitted like its normal art, the focus with a faint glow beyond
    the button), a scene and a trophy stage with their depth maps, the thumbnail, and a particle sheet of eight
    colored discs in a 4 x 2 grid on the generators' 1774 x 887 canvas."""

    COLOURS = [(1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0), (1.0, 1.0, 0.0), (1.0, 0.0, 1.0), (0.0, 1.0, 1.0),
               (1.0, 1.0, 1.0), (1.0, 0.5, 0.0)]
    WORLD = ac.LOOKS_DIR / "verdant-meadow"

    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        root = Path(cls.temp.name)
        cls.raw, cls.looks = root / "raw", root / "Looks"
        cls.raw.mkdir()
        manifest = build_look.init_manifest(cls.WORLD)
        for slot, frame in manifest["frames"].items():
            frame["image"]["light"] = cls.make_raw(slot, None)
            for state, entries in frame.get("states", {}).items():
                entries["light"] = {**cls.make_raw(slot, state), "cropLike": "image"}
        manifest["frames"]["card"]["padding"] = "measured"
        manifest["frames"]["card"].pop("narrowPadding", None)
        manifest["frames"]["button"]["padding"] = [12, 10, 12, 10]
        manifest["frames"]["button"].pop("narrowPadding", None)
        manifest["frames"]["tray"].pop("padding", None)
        yy, xx = np.mgrid[0:1024, 0:1536]
        scene = np.dstack([0.2 + 0.6 * xx / 1535, 0.3 + 0.4 * yy / 1023, 0.4 + 0.2 * np.cos(yy / 70.0)])
        Image.fromarray(np.round(scene * 255).astype(np.uint8)).save(cls.raw / "scene.png")
        Image.fromarray(np.round(scene[::-1] * 255).astype(np.uint8)).save(cls.raw / "trophy.png")
        Image.fromarray(np.round(np.tile(np.linspace(0, 1, 518)[:, None], (1, 784)) * 65535).astype(np.uint16)).save(
            cls.raw / "depth-raw.png")
        scene_json = manifest["scene"]
        scene_json["image"] = {"light": {"source": "raw/scene.png"}}
        scene_json["depth"] = {"light": {"source": "raw/depth-raw.png", "blur": 3}}
        scene_json["rooms"]["trophy"] = {"image": {"light": {"source": "raw/trophy.png"}},
                                         "depth": {"light": {"source": "raw/depth-raw.png", "blur": 3}}}
        cls.make_sheet(cls.raw / "particles.png", empty=None)
        manifest["particles"]["image"] = {"light": {"source": "raw/particles.png"}}
        cls.manifest = manifest
        cls.manifest_path = root / "manifest.json"
        cls.manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
        cls.code, cls.output = quiet(build_look.main, [str(cls.manifest_path), "--out", str(cls.looks)])
        cls.built = cls.looks / "verdant-meadow"

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    @classmethod
    def make_raw(cls, slot: str, state: str | None) -> dict:
        """A generator's delivery of a shipped frame: enlarged 3x on a larger canvas. The focus art is the normal art on
        the same canvas with a faint glow around it, as the generator draws a focus state."""
        name = f"{slot}-{state}-light.png" if state and state != "focus" else f"{slot}-light.png"
        with Image.open(cls.WORLD / "frames" / name) as image:
            art = ac.rgba_array(image)
        h, w = art.shape[:2]
        canvas = on_canvas(ac.resize_rgba(art, (w * 3, h * 3)), w * 3 + 80, h * 3 + 91, 37, 51)
        if state == "focus":
            glow = np.zeros_like(canvas)
            glow[20:h * 3 + 71, 20:w * 3 + 57] = (1.0, 0.85, 0.3, 20 / 255)
            canvas = np.where(canvas[..., 3:4] > 0, canvas, glow)
        save(canvas, cls.raw / f"{slot}-{state or 'image'}.png")
        return {"source": f"raw/{slot}-{state or 'image'}.png"}

    @classmethod
    def make_sheet(cls, path: Path, empty: int | None) -> None:
        width, height = 1774, 887
        yy, xx = np.mgrid[0:height, 0:width]
        sheet = np.zeros((height, width, 4))
        for index, colour in enumerate(cls.COLOURS):
            if index == empty:
                continue
            column, row = index % 4, index // 4
            cx, cy = (column + 0.5) * width / 4, (row + 0.5) * height / 2
            inside = (xx - cx) ** 2 + (yy - cy) ** 2 <= 150 ** 2
            sheet[inside] = (*colour, 1.0)
        save(sheet, path)

    def test_the_build_writes_a_complete_valid_world_look(self):
        self.assertEqual(self.code, 0, self.output)
        self.assertEqual(ac.validate_look(self.built), [])
        look = json.loads((self.built / "look.json").read_text(encoding="utf-8"))
        self.assertNotIn("ambient", look)
        self.assertEqual(look["particles"], {"image": {"light": "particles/particles-light.png"}, "columns": 4, "rows": 2,
                                             "emitters": self.manifest["particles"]["emitters"]})
        self.assertEqual(look["scene"]["thumbnail"], {"light": "scene/thumb-light.jpg"})
        self.assertEqual(look["scene"]["rooms"]["trophy"], {"image": {"light": "scene/trophy-light.jpg"},
                                                            "depth": {"light": "scene/trophy-depth-light.png"}})
        self.assertEqual(look["celebration"], self.manifest["celebration"])
        self.assertEqual(ac.jpeg_header(self.built / "scene" / "thumb-light.jpg")[:2], (384, 256))
        self.assertEqual(ac.jpeg_header(self.built / "scene" / "trophy-light.jpg")[:2], (1536, 1024))

    def test_a_frames_padding_is_measured_from_the_built_art_or_given(self):
        look = json.loads((self.built / "look.json").read_text(encoding="utf-8"))
        card = look["frames"]["card"]
        self.assertEqual((card["padding"], card["narrowPadding"]), padding.look_padding(self.built)["card"])
        for key in ("padding", "narrowPadding"):
            self.assertTrue(all(0 < p <= i for p, i in zip(card[key], card["insets"])), card)
        self.assertEqual(look["frames"]["button"]["padding"], [12, 10, 12, 10])
        self.assertNotIn("narrowPadding", look["frames"]["button"], "a padding given in numbers has no narrow one unless given")
        self.assertNotIn("padding", look["frames"]["tray"], "the board's tray holds no text")
        self.assertEqual(list(card)[:5], ["image", "insets", "padding", "narrowPadding", "scale"])

    def test_the_particle_sheet_is_rebuilt_cell_by_cell_without_bleeding(self):
        with Image.open(self.built / "particles" / "particles-light.png") as image:
            self.assertEqual((image.mode, image.size), ("RGBA", (512, 256)))
            sheet = np.asarray(image).astype(float) / 255.0
        for index, colour in enumerate(self.COLOURS):
            column, row = index % 4, index // 4
            cell = sheet[row * 128:(row + 1) * 128, column * 128:(column + 1) * 128]
            solid = cell[cell[..., 3] > 0.99][:, :3]
            self.assertGreater(len(solid), 1000, index)
            np.testing.assert_allclose(solid.mean(axis=0), colour, atol=0.02, err_msg=f"frame {index + 1}")
            border = np.concatenate([cell[:2].reshape(-1, 4), cell[-2:].reshape(-1, 4), cell[:, :2].reshape(-1, 4),
                                     cell[:, -2:].reshape(-1, 4)])
            self.assertLess(border[:, 3].max(), 1 / 255, f"frame {index + 1} bleeds into its neighbors")

    def test_state_art_is_fitted_with_its_normal_arts_box(self):
        with Image.open(self.built / "frames" / "buttonPrimary-light.png") as normal, \
                Image.open(self.built / "frames" / "buttonPrimary-focus-light.png") as focus:
            normal_alpha = np.asarray(normal)[..., 3].astype(int)
            focus_alpha = np.asarray(focus)[..., 3].astype(int)
        self.assertLessEqual(np.abs(normal_alpha - focus_alpha).mean(), 2.0, "the focus art lines up with the normal art")
        piece = ac.frame_pieces(self.built)["buttonPrimary"]
        own_box = fit_frame.fit_piece(self.raw / "buttonPrimary-focus.png", piece, floor=8 / 255).rgba8[..., 3].astype(int)
        self.assertGreater(np.abs(normal_alpha - own_box).mean(), 4.0, "control: fitted to its own box, the glow shrinks it")

    def test_check_passes_on_the_built_world_look(self):
        code, output = quiet(build_look.main, [str(self.manifest_path), "--out", str(self.looks), "--check"])
        self.assertEqual(code, 0, output)
        self.assertIn("0 differ", output)

    def test_a_particle_sheet_with_an_empty_frame_is_refused(self):
        with tempfile.TemporaryDirectory() as temp:
            self.make_sheet(Path(temp) / "particles.png", empty=7)
            manifest = json.loads(json.dumps(self.manifest))
            manifest["sources"] = str(self.manifest_path.parent)
            manifest["particles"]["image"]["light"] = {"source": str(Path(temp) / "particles.png")}
            path = Path(temp) / "manifest.json"
            path.write_text(json.dumps(manifest), encoding="utf-8")
            code, output = quiet(build_look.main, [str(path), "--out", str(Path(temp) / "Looks")])
            self.assertFalse((Path(temp) / "Looks").exists())
        self.assertEqual(code, 1)
        self.assertIn("the sheet's frames 8 are empty", output)


# ----------------------------------------------------------------------------------------------------------------
# fit_frame.py on the command line
# ----------------------------------------------------------------------------------------------------------------

class FitFrameCommandTests(unittest.TestCase):
    def test_fit_then_grade_on_the_command_line(self):
        with tempfile.TemporaryDirectory() as temp:
            raw = save(on_canvas(rounded_rect(600, 200, 60, (0.95, 0.75, 0.2)), 800, 500, 90, 140), Path(temp) / "raw.png")
            code, output = quiet(fit_frame.main, [str(raw), "--piece", "buttonPrimary", "--out", str(Path(temp) / "light.png")])
            self.assertEqual(code, 0, output)
            self.assertIn("50% wider than the piece", output)
            code, output = quiet(fit_frame.main, ["--dark-from", str(Path(temp) / "light.png"), "--out",
                                                  str(Path(temp) / "dark.png")])
            self.assertEqual(code, 0, output)
            with Image.open(Path(temp) / "light.png") as light, Image.open(Path(temp) / "dark.png") as dark:
                self.assertEqual((light.mode, light.size, dark.size), ("RGBA", (192, 96), (192, 96)))
                np.testing.assert_array_equal(np.asarray(light)[..., 3], np.asarray(dark)[..., 3])

    def test_a_checkerboard_raw_is_refused_and_nothing_is_written(self):
        with tempfile.TemporaryDirectory() as temp:
            art = on_canvas(rounded_rect(600, 200, 60), 800, 500, 100, 150)
            raw = save(over(art, checkerboard(800, 500, 16)), Path(temp) / "raw.png")
            code, output = quiet(fit_frame.main, [str(raw), "--piece", "button", "--out", str(Path(temp) / "out.png")])
            self.assertEqual(code, 1)
            self.assertIn("painted checkerboard (16 px squares)", output)
            self.assertFalse((Path(temp) / "out.png").exists())


# ----------------------------------------------------------------------------------------------------------------
# Sprite sheets
# ----------------------------------------------------------------------------------------------------------------

class BuildSpritesTests(unittest.TestCase):
    """Builds a 3 x 2 sheet of 24 px frames: shapes of every alpha at different places in their frames, one frame
    empty, the color under fully transparent pixels random (which the build clears). Every frame is drawn back from its
    trimmed box and offset exactly; a changed pin, a grid that doesn't divide the image or a frame too large for a page
    is refused with the sheet named; --check passes on the build and names a changed file."""

    FRAME = 24

    # Each frame's shape: its box in the frame (x, y, width, height); frame 5 is empty.
    SHAPES = [(2, 3, 10, 6), (0, 0, 24, 24), (15, 17, 9, 7), (5, 9, 1, 1), None, (20, 0, 4, 12)]

    # Each shape's color. A page keeps its alpha exactly and its colors to within this much of the source's. The color of
    # the outermost two pixels blends into what is beside them, which the soft edges of real art hide.
    COLORS = [(200, 60, 40), (40, 160, 70), (50, 80, 210), (230, 200, 60), None, (150, 90, 170)]
    COLOR_TOLERANCE = 12
    SOFT_EDGE = 2

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        root = Path(self.temp.name)
        self.art, self.out = root / "art", root / "Sprites"
        folder = self.art / "fx" / "test_fx"
        folder.mkdir(parents=True)
        rng = np.random.default_rng(7)
        sheet = rng.integers(0, 256, (2 * self.FRAME, 3 * self.FRAME, 4), dtype=np.uint8)
        sheet[..., 3] = 0
        for index, shape in enumerate(self.SHAPES):
            if shape is None:
                continue
            x, y, w, h = shape
            left, top = (index % 3) * self.FRAME, (index // 3) * self.FRAME
            sheet[top + y:top + y + h, left + x:left + x + w, 3] = rng.integers(1, 256, (h, w), dtype=np.uint8)
            sheet[top + y:top + y + h, left + x:left + x + w, :3] = self.COLORS[index]
        x, y, w, h = self.SHAPES[0]
        sheet[y + 1:y + h, x:x + w, 3] = 255
        self.source = sheet
        Image.fromarray(sheet, "RGBA").save(folder / "test_fx_sheet.png")
        meta = {"name": "test_fx", "image": "test_fx_sheet.png", "frame_width": self.FRAME, "frame_height": self.FRAME,
                "frame_count": 6, "columns": 3, "rows": 2, "fps": 12, "loop": False}
        (folder / "test_fx.json").write_text(json.dumps(meta), encoding="utf-8")
        self.manifest = root / "sprites.json"
        self.write_manifest()

    def tearDown(self):
        self.temp.cleanup()

    def write_manifest(self, **change):
        folder = self.art / "fx" / "test_fx"
        sheet = {"name": "test_fx", "source": "fx/test_fx",
                 "png": {"sha256": ac.sha256_file(folder / "test_fx_sheet.png")},
                 "json": {"sha256": ac.sha256_file(folder / "test_fx.json")}, "scale": 1, "pack": None}
        sheet.update(change)
        self.manifest.write_text(json.dumps({"schema": 1, "sheets": [sheet]}), encoding="utf-8")

    def run_build(self, *extra):
        return quiet(build_sprites.main, [str(self.manifest), "--art", str(self.art), "--out", str(self.out), *extra])

    def built(self):
        code, output = self.run_build()
        self.assertEqual(code, 0, output)
        return json.loads((self.out / "test_fx" / "test_fx.json").read_text(encoding="utf-8"))

    def assert_drawn_as(self, built, source, what):
        """Checks that a built frame has the source's alpha exactly and its colors as closely as they are drawn."""
        np.testing.assert_array_equal(built[..., 3], source[..., 3], f"{what}: alpha")
        inside = self.inside(source[..., 3] > 0)
        off = np.abs(built[inside][:, :3].astype(int) - source[inside][:, :3])
        self.assertLessEqual(int(off.max(initial=0)), self.COLOR_TOLERANCE, f"{what}: color")

    def inside(self, art):
        """The art's pixels that lie further in than its soft edge."""
        reach = range(-self.SOFT_EDGE, self.SOFT_EDGE + 1)
        padded = np.pad(art, self.SOFT_EDGE)
        moved = [np.roll(padded, (dy, dx), (0, 1)) for dy in reach for dx in reach]
        return np.all(moved, axis=0)[self.SOFT_EDGE:-self.SOFT_EDGE, self.SOFT_EDGE:-self.SOFT_EDGE]

    def test_every_frame_is_drawn_back_from_its_trimmed_box(self):
        shipped = self.built()
        self.assertNotIn("image", shipped)
        self.assertEqual(shipped["source_sha256"]["png"], ac.sha256_file(self.art / "fx" / "test_fx" / "test_fx_sheet.png"))
        pages = []
        for page in shipped["atlas"]["pages"]:
            with Image.open(self.out / "test_fx" / page["file"]) as image:
                self.assertEqual((image.format, image.size), ("WEBP", (page["width"], page["height"])))
                self.assertLessEqual(max(image.size), build_sprites.MAX_PAGE)
                pages.append(np.asarray(image.convert("RGBA")))
        for index, (page, x, y, w, h, dx, dy) in enumerate(shipped["atlas"]["frames"]):
            cell = np.zeros((self.FRAME, self.FRAME, 4), dtype=np.uint8)
            if w:
                cell[dy:dy + h, dx:dx + w] = pages[page][y:y + h, x:x + w]
            left, top = (index % 3) * self.FRAME, (index // 3) * self.FRAME
            self.assert_drawn_as(cell, self.source[top:top + self.FRAME, left:left + self.FRAME], f"frame {index}")
        self.assertEqual(shipped["atlas"]["frames"][4], [0, 0, 0, 0, 0, 0, 0], "the empty frame keeps no pixels")
        self.assertEqual(shipped["atlas"]["frames"][0][3:], [14, 10, 0, 1], "a box is trimmed to its pixels and a 2 px margin")

    def test_each_page_names_its_source_in_its_xmp(self):
        shipped = self.built()
        data = (self.out / "test_fx" / shipped["atlas"]["pages"][0]["file"]).read_bytes()
        self.assertEqual((data[:4], data[8:12]), (b"RIFF", b"WEBP"))
        self.assertIn(f"from source sha256:{shipped['source_sha256']['png']}".encode(), data)

    def test_check_passes_on_the_build_and_names_a_changed_file(self):
        self.built()
        code, output = self.run_build("--check")
        self.assertEqual(code, 0, output)
        page = self.out / "test_fx" / "test_fx_p0.webp"
        page.write_bytes(page.read_bytes() + b"\0")
        code, output = self.run_build("--check")
        self.assertEqual(code, 1, output)
        self.assertIn("test_fx/test_fx_p0.webp: differs from what the manifest builds", output)

    def test_a_changed_source_is_refused_with_the_sheet_named(self):
        self.write_manifest(png={"sha256": "0" * 64})
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: test_fx_sheet.png has sha256", output)
        self.assertFalse((self.out / "test_fx").exists(), "nothing is written")

    def test_a_grid_that_doesnt_divide_the_image_is_refused(self):
        folder = self.art / "fx" / "test_fx"
        meta = json.loads((folder / "test_fx.json").read_text(encoding="utf-8"))
        meta["frame_width"] = 25
        (folder / "test_fx.json").write_text(json.dumps(meta), encoding="utf-8")
        self.write_manifest()
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: the image is 72x48, not its frame grid 75x48", output)

    def test_a_frame_too_large_for_a_page_is_refused(self):
        limit = build_sprites.MAX_PAGE
        build_sprites.MAX_PAGE = 30
        try:
            code, output = self.run_build()
        finally:
            build_sprites.MAX_PAGE = limit
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: frame 2 is 24x24 trimmed, too large for a 30 px page", output)

    def test_a_manifests_segments_ship_with_the_sheet(self):
        self.write_manifest(segments={"calm": [3, 6]})
        shipped = self.built()
        self.assertEqual(shipped["segments"], {"calm": [3, 6]})

    def test_a_manifests_layer_takes_the_place_of_the_sources_note(self):
        folder = self.art / "fx" / "test_fx"
        meta = json.loads((folder / "test_fx.json").read_text(encoding="utf-8"))
        meta["layer"] = "above the board, below the HUD"
        (folder / "test_fx.json").write_text(json.dumps(meta), encoding="utf-8")
        self.write_manifest(layer=None)
        self.assertNotIn("layer", self.built())
        self.write_manifest(layer="under_letter")
        self.assertEqual(self.built()["layer"], "under_letter")
        self.write_manifest()
        self.assertEqual(self.built()["layer"], "above the board, below the HUD", "without one, the source's keys ship as they were")

    def test_a_rim_lines_each_frames_art_behind_it_and_stays_in_its_frame(self):
        # A light rim for dark art (the Locked tile's chains): drawn round each frame's opaque pixels, behind them, and
        # never across into the next frame.
        self.write_manifest(rim={"color": "#F0E6D2", "width": 2, "opacity": 0.75})
        shipped = self.built()
        pages = []
        for page in shipped["atlas"]["pages"]:
            with Image.open(self.out / "test_fx" / page["file"]) as image:
                pages.append(np.asarray(image.convert("RGBA")))

        def frame(index):
            page, x, y, w, h, dx, dy = shipped["atlas"]["frames"][index]
            cell = np.zeros((self.FRAME, self.FRAME, 4), dtype=np.uint8)
            if w:
                cell[dy:dy + h, dx:dx + w] = pages[page][y:y + h, x:x + w]
            return cell

        source = self.source[0:self.FRAME, 0:self.FRAME]
        built = frame(0)
        opaque = source[..., 3] == 255
        np.testing.assert_array_equal(built[opaque][:, 3], source[opaque][:, 3], "fully opaque art stays opaque")
        off = np.abs(built[self.inside(opaque)].astype(int) - source[self.inside(opaque)])
        self.assertLessEqual(int(off.max()), self.COLOR_TOLERANCE, "and is drawn over its rim, unchanged")
        x, y, w, h = self.SHAPES[0]
        self.assertEqual(int(source[y + h + 1, x, 3]), 0, "the source is clear just below its art")
        self.assertEqual(int(built[y + h + 1, x, 3]), 191, "2 px below the art, the rim at 75%")
        rim = built[y + h:y + h + 2, x + 2:x + w - 2, :3].astype(int).mean(axis=(0, 1))
        self.assertGreater(rim.min(), 150, f"in its light color, not the art's red or the clear black beside it ({rim})")
        self.assertEqual(int(built[y + h + 3, x, 3]), 0, "and nothing past the rim's width")
        self.assertEqual(int(frame(4)[..., 3].max()), 0, "an empty frame stays empty")

    def test_a_manifests_frames_keep_only_those_frames_in_their_order(self):
        # The Anchor's chain border is drawn still, from the hold loop's first frame: the sheet ships that frame alone.
        self.write_manifest(frames=[3, 1])
        shipped = self.built()
        self.assertEqual(shipped["frame_count"], 2)
        self.assertEqual(shipped["frames_from_source"], [3, 1])
        self.assertEqual(len(shipped["atlas"]["frames"]), 2)
        pages = []
        for page in shipped["atlas"]["pages"]:
            with Image.open(self.out / "test_fx" / page["file"]) as image:
                pages.append(np.asarray(image.convert("RGBA")))
        for kept, source_index in enumerate([2, 0]):
            page, x, y, w, h, dx, dy = shipped["atlas"]["frames"][kept]
            sx, sy, sw, sh = self.SHAPES[source_index]
            self.assertEqual((dx, dy), (max(0, sx - 2), max(0, sy - 2)), f"frame {kept + 1} is the source's frame {source_index + 1}")
            left, top = (source_index % 3) * self.FRAME, (source_index // 3) * self.FRAME
            np.testing.assert_array_equal(pages[page][y:y + h, x:x + w][..., 3],
                                          self.source[top + dy:top + dy + h, left + dx:left + dx + w][..., 3])

    def test_a_manifests_frames_must_be_in_the_sheet(self):
        self.write_manifest(frames=[2, 7])
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: frame 7 is past the sheet's 6 frames", output)
        self.write_manifest(frames=[])
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("the frames must list frames counted from 1, each once", output)

    AURA = {"color": "#FF8040", "strength_min": 0.3, "strength_max": 0.6, "pulse_period_ms": 900, "spread_px": 2, "blur_px": 2}

    def aura_frame(self, shipped, index):
        """Draws an aura frame back from its trimmed box, at the aura's half size with its pad."""
        aura = shipped["aura"]
        pages = []
        for page in aura["atlas"]["pages"]:
            with Image.open(self.out / "test_fx" / page["file"]) as image:
                pages.append(np.asarray(image.convert("RGBA")))
        page, x, y, w, h, dx, dy = aura["atlas"]["frames"][index]
        cell = np.zeros((aura["frame_height"], aura["frame_width"], 4), dtype=np.uint8)
        if w:
            cell[dy:dy + h, dx:dx + w] = pages[page][y:y + h, x:x + w]
        return cell

    def test_an_aura_is_derived_per_frame_at_half_size_and_ships_beside_the_sheet(self):
        # The enraged aura: each frame's alpha, padded by the glow's reach, halved, dilated by the spread and
        # blurred, as white the game tints and pulses; its own pages in the sheet's folder, its numbers in its JSON.
        self.write_manifest(aura=self.AURA)
        shipped = self.built()
        aura = shipped["aura"]
        pad = self.AURA["spread_px"] + 3 * self.AURA["blur_px"]
        self.assertEqual(aura["pad_px"], pad)
        self.assertEqual(aura["scale"], 2)
        self.assertEqual((aura["frame_width"], aura["frame_height"]), ((self.FRAME + 2 * pad + 1) // 2,) * 2)
        for key in ("color", "strength_min", "strength_max", "pulse_period_ms"):
            self.assertEqual(aura[key], self.AURA[key])
        self.assertTrue(all(page["file"].startswith("test_fx_aura_p") for page in aura["atlas"]["pages"]))
        self.assertTrue((self.out / "test_fx" / aura["atlas"]["pages"][0]["file"]).is_file())
        first = self.aura_frame(shipped, 0)
        x, y, w, h = self.SHAPES[0]
        cx, cy = (pad + x + w // 2) // 2, (pad + y + h // 2) // 2
        self.assertGreater(int(first[cy, cx, 3]), 0, "the glow covers the art")
        self.assertTrue(np.all(first[..., :3][first[..., 3] > 0] == 255), "the glow is white, for the game to tint")
        edge_x = (pad + x + w + self.AURA["spread_px"]) // 2
        self.assertGreater(int(first[cy, edge_x, 3]), 0, "and reaches past it by the spread")
        self.assertEqual(int(first[0, 0, 3]), 0, "and fades out far from it")
        self.assertEqual(int(self.aura_frame(shipped, 4)[..., 3].max()), 0, "an empty frame has no glow")

    def test_an_aura_builds_the_same_bytes_every_time_and_check_covers_it(self):
        self.write_manifest(aura=self.AURA)
        self.built()
        code, output = self.run_build("--check")
        self.assertEqual(code, 0, output)
        page = next((self.out / "test_fx").glob("test_fx_aura_p0.webp"))
        page.write_bytes(page.read_bytes()[:-1] + b"x")
        code, output = self.run_build("--check")
        self.assertEqual(code, 1, output)
        self.assertIn("test_fx/test_fx_aura_p0.webp: differs from what the manifest builds", output)

    def test_an_aura_needs_its_colour_strengths_pulse_spread_and_blur(self):
        self.write_manifest(aura={"color": "orange", "spread_px": 0})
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("the aura needs a #rrggbb color, strengths from 0 to 1 (the least first), a pulse period and a spread and blur in px", output)

    def test_a_rim_needs_a_colour_and_a_width_of_1_to_4(self):
        self.write_manifest(rim={"color": "light", "width": 9})
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("the rim needs a #rrggbb color, a width of 1 to 4 px and an opacity above 0 and at most 1", output)

    def test_a_segment_past_the_frames_or_set_twice_is_refused(self):
        self.write_manifest(segments={"calm": [3, 7]})
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: the segment 'calm' ends at frame 7, past the sheet's 6 frames", output)
        folder = self.art / "fx" / "test_fx"
        meta = json.loads((folder / "test_fx.json").read_text(encoding="utf-8"))
        meta["segments"] = {"calm": [1, 2]}
        (folder / "test_fx.json").write_text(json.dumps(meta), encoding="utf-8")
        self.write_manifest(segments={"calm": [3, 6]})
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        self.assertIn("test_fx: the source names segments of its own", output)

    def test_manifest_problems_are_named_together(self):
        self.manifest.write_text(json.dumps({"schema": 2, "sheets": [{"name": "Bad Name", "scale": 2, "pack": "No",
                                                                       "segments": {"calm": [0, 3]}, "layer": "sky"}]}),
                                 encoding="utf-8")
        code, output = self.run_build()
        self.assertEqual(code, 2, output)
        for problem in ("schema must be 1", "lower-case words joined by underscores", "the source folder is missing",
                        "the png needs its sha256", "only the painted size", "the pack must be null",
                        "the segments must name [first, last] frames, counted from 1",
                        'the layer must be null or "under_letter"'):
            self.assertIn(problem, output)


if __name__ == "__main__":
    unittest.main(verbosity=2)
