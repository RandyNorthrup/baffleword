# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Shared helpers for Baffleword's art pipeline (tools/art-pipeline).

Image checks and I/O, premultiplied resampling, 9-slice fitting, background analysis, grades, and reading and
validating look folders. Images are numpy float arrays in 0..1, height x width x channels, with straight (not
premultiplied) alpha unless a name says otherwise. Every PNG is written the same way (Pillow, zlib level 9, one
Comment chunk), so the same inputs give the same bytes.

The look format (frame slots, rooms, states, variants, kinds, fills, play styles, seasons, color tokens, ambient
presets, particle motions and celebration colourways) is read from the app's own C# sources, so the checks here follow
the game's validator (src/Baffleword.App/Looks/LookReader.cs) without a second copy of its lists.
"""

from __future__ import annotations

import functools
import hashlib
import io
import json
import re
import struct
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image
from PIL.PngImagePlugin import PngInfo

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
LOOKS_DIR = REPO / "src" / "Baffleword.App" / "Assets" / "Looks"
DEFAULT_LOOK = LOOKS_DIR / "tabletop"
APP_LOOKS_SOURCE = REPO / "src" / "Baffleword.App" / "Looks"
AMBIENT_SOURCE = REPO / "src" / "Baffleword.Fx" / "Engine" / "Presets" / "AmbientPresets.cs"
TITLE_EFFECTS_SOURCE = REPO / "src" / "Baffleword.Fx" / "Engine" / "Presets" / "TitlePresets.cs"
PARTICLE_MOTION_SOURCE = REPO / "src" / "Baffleword.Fx" / "Engine" / "Particles" / "FxParticleMotion.cs"
GRADES_FILE = HERE / "grades.json"

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
LUMA = np.array([0.2126, 0.7152, 0.0722])   # Rec. 709 (sRGB) luminance weights
LANCZOS = Image.Resampling.LANCZOS

# Alpha at or below this is background: it is trimmed away and cleared to transparent black.
ALPHA_FLOOR = 4 / 255
# Alpha that rounds to 0 in 8 bits: color under it is meaningless.
ALPHA_EPS = 0.5 / 255
# Art with real transparency has at least this share of pixels below NEAR_TRANSPARENT (a rounded corner is enough).
MIN_TRANSPARENT_SHARE = 0.001
NEAR_TRANSPARENT = 0.1
# A body whose alpha sits on one level from 240 to 254 was meant to be opaque (image generators write 253).
PLATEAU_MIN = 240
PLATEAU_SHARE = 0.5
# A flat background: this share of the border within this distance (per channel) of its median color.
FLAT_TOLERANCE = 0.06
FLAT_SHARE = 0.9
# Keying a flat color: distance (per channel) that is surely background, and the soft ramp above it.
KEY_TOLERANCE = 0.08
KEY_SOFTNESS = 0.10
KEY_EDGE_PIXELS = 3
# 9-slice checks: a region is empty below this share of solid pixels (alpha >= 0.5).
MIN_COVERAGE = 0.10
# Stretched edges: detail along the run that a smooth (quadratic) trend can't follow, at the 98th percentile of the
# slices, so a detail of 2% of the edge's length counts but one odd column doesn't.
STRETCH_LIMIT = 0.05
STRETCH_PERCENTILE = 98
# Stretched center: mean step between neighboring pixels (texture smears when stretched).
DETAIL_LIMIT = 0.03
# Tiled pieces: a seam when the wrap-around step is this large and this many times the typical step.
SEAM_LIMIT = 0.02
SEAM_RATIO = 4.0
# The game's scene checks (LookReader.cs): a 3:2 master within 1.5% and a depth map of the same shape within 2%.
MASTER_ASPECT = 1.5
MASTER_ASPECT_TOLERANCE = 0.015
DEPTH_ASPECT_TOLERANCE = 0.02
MAX_PARALLAX = 0.03
MAX_SCALE = 4
FRACTION_SLACK = 1e-6
# The title's checks (LookReader.Title.cs): a sprite's art has its box's shape within 3%, a letter tilts at most 45
# degrees, and a pin names these edges.
TITLE_SHAPE_TOLERANCE = 0.03
MAX_LETTER_ANGLE = 45.0
TITLE_EDGES = ("left", "top", "right", "bottom")
# The particle checks (LookReader.Particles.cs and SheetAmbient.cs): a sheet of 1 to 16 columns and rows, an emitter's
# rate (particles a second per megapixel) above 0 and at most 40, its size a share of its region's shorter edge above 0
# and at most 0.2, and its angle in degrees from -360 to 360.
MAX_SHEET_GRID = 16
MAX_EMITTER_RATE = 40.0
MAX_EMITTER_SIZE = 0.2
MAX_EMITTER_ANGLE = 360.0


class ArtError(Exception):
    """A problem with an input, a manifest or an output. The message says what to do."""


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def outside_looks(path: Path, what: str) -> Path:
    """Refuses a report path inside the shipped Looks folder: every JSON and PNG under it ships with the game."""
    resolved = Path(path).resolve()
    if resolved == LOOKS_DIR or LOOKS_DIR in resolved.parents:
        raise ArtError(f"{what} {resolved} is inside {LOOKS_DIR}, and every JSON and PNG there ships with the game; "
                       "write it somewhere else")
    return resolved


def sha256_file(path: Path) -> str:
    return sha256_bytes(Path(path).read_bytes())


# ----------------------------------------------------------------------------------------------------------------
# Reading images
# ----------------------------------------------------------------------------------------------------------------

def sniff(data: bytes) -> str | None:
    """The image format from its magic bytes: PNG, JPEG or WEBP."""
    if data.startswith(PNG_SIGNATURE):
        return "PNG"
    if data[:3] == b"\xff\xd8\xff":
        return "JPEG"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "WEBP"
    return None


@dataclass(frozen=True)
class Source:
    """A decoded input image and the SHA-256 of its file."""

    path: Path
    sha256: str
    image: Image.Image
    warnings: tuple[str, ...] = ()


def load_image(path: Path, formats: tuple[str, ...] = ("PNG", "JPEG", "WEBP")) -> Source:
    """Reads an image, checking its magic bytes and decoding it completely."""
    path = Path(path)
    try:
        data = path.read_bytes()
    except OSError as error:
        raise ArtError(f"cannot read {path}: {error}") from error
    kind = sniff(data)
    if kind not in formats:
        raise ArtError(f"{path} is not a {' or '.join(formats)} image (it starts with {data[:8].hex(' ')})")
    try:
        with Image.open(io.BytesIO(data)) as opened:
            opened.load()
            if opened.format != kind:
                raise ArtError(f"{path} has {kind} magic bytes but decodes as {opened.format}")
            image = opened.copy()
    except (OSError, SyntaxError, ValueError, Image.DecompressionBombError) as error:
        raise ArtError(f"{path} does not decode as {kind}: {error}") from error
    warnings = []
    if image.info.get("icc_profile"):
        warnings.append(f"{path.name} embeds a color profile; it is read as sRGB")
    image.info = {}
    return Source(path, sha256_bytes(data), image, tuple(warnings))


def rgba_array(image: Image.Image) -> np.ndarray:
    """Straight-alpha RGBA as float64 0..1."""
    if image.mode in ("I", "I;16", "I;16B", "I;16L", "F"):
        raise ArtError(f"a {image.mode} image is not a color image")
    return np.asarray(image.convert("RGBA"), dtype=np.float64) / 255.0


def rgb_array(image: Image.Image, what: str) -> np.ndarray:
    """Opaque RGB as float64 0..1; refuses an image with transparency (a scene is opaque)."""
    if "A" in image.getbands() or "transparency" in image.info:
        alpha = np.asarray(image.convert("RGBA"))[..., 3]
        if alpha.min() < 255:
            raise ArtError(f"{what} has transparent pixels; a scene is opaque")
    return np.asarray(image.convert("RGB"), dtype=np.float64) / 255.0


def grey_array(image: Image.Image, what: str) -> np.ndarray:
    """A grayscale map (8-bit, 16-bit or float) as float64 0..1."""
    if image.mode == "L":
        return np.asarray(image, dtype=np.float64) / 255.0
    if image.mode in ("I;16", "I;16B", "I;16L"):
        return np.asarray(image, dtype=np.float64) / 65535.0
    if image.mode == "I":
        values = np.asarray(image, dtype=np.float64)
        return values / (65535.0 if values.max() > 255 else 255.0)
    if image.mode == "F":
        return np.clip(np.asarray(image, dtype=np.float64), 0.0, 1.0)
    if image.mode in ("RGB", "RGBA"):
        rgb = np.asarray(image.convert("RGB"), dtype=np.int16)
        if np.abs(rgb[..., 0] - rgb[..., 1]).max() > 1 or np.abs(rgb[..., 0] - rgb[..., 2]).max() > 1:
            raise ArtError(f"{what} is in color; a depth map is grayscale")
        return rgb[..., 0].astype(np.float64) / 255.0
    raise ArtError(f"{what} is a {image.mode} image; a depth map is grayscale")


def png_header(path: Path) -> tuple[int, int, int, int]:
    """Width, height, bit depth and color type from a PNG's header, without decoding it."""
    with Path(path).open("rb") as stream:
        head = stream.read(26)
    if len(head) < 26 or not head.startswith(PNG_SIGNATURE) or head[12:16] != b"IHDR":
        raise ArtError(f"{path} is not a PNG image")
    width, height, depth, colour = struct.unpack(">IIBB", head[16:26])
    return width, height, depth, colour


PNG_COLOUR_TYPES = {0: "grayscale", 2: "RGB", 3: "palette", 4: "grayscale with alpha", 6: "RGBA"}

# The JPEG start-of-frame markers (baseline, extended, progressive, lossless; not DHT, JPG or DAC).
_JPEG_FRAMES = set(range(0xC0, 0xD0)) - {0xC4, 0xC8, 0xCC}
# JPEG components as a PNG color type, so the two read the same way: 1 component is grayscale, 3 are color.
_JPEG_COLOUR = {1: 0, 3: 2}


def jpeg_header(path: Path) -> tuple[int, int, int, int]:
    """Width, height, bit depth and color type (as PNG numbers them) from a JPEG's frame header, without decoding it.

    It walks the marker segments from the start of the image to the first start-of-frame segment, as the game's
    JpegHeader.cs does."""
    data = Path(path).read_bytes()[:1 << 20]
    if len(data) < 4 or data[0] != 0xFF or data[1] != 0xD8:
        raise ArtError(f"{path} is not a JPEG image")
    position = 2
    while position + 1 < len(data):
        if data[position] != 0xFF:
            break
        marker = data[position + 1]
        position += 2
        if marker == 0xFF:
            position -= 1
            continue
        if marker == 0x01 or 0xD0 <= marker <= 0xD7:
            continue
        if marker in (0xDA, 0xD9) or position + 2 > len(data):
            break
        length = struct.unpack(">H", data[position:position + 2])[0]
        if length < 2:
            break
        if marker in _JPEG_FRAMES:
            if length < 8 or position + 8 > len(data):
                break
            depth, height, width, components = struct.unpack(">BHHB", data[position + 2:position + 8])
            if width == 0 or height == 0:
                break
            return width, height, depth, _JPEG_COLOUR.get(components, -components)
        position += length
    raise ArtError(f"{path} is not a JPEG image with a frame header")


def image_header(path: Path, allow_jpeg: bool = False) -> tuple[int, int, int, int]:
    """The header of a PNG, or of a JPEG where allowed (scene paintings may be JPEG)."""
    try:
        return png_header(path)
    except ArtError:
        if not allow_jpeg:
            raise
    return jpeg_header(path)


# ----------------------------------------------------------------------------------------------------------------
# Writing images
# ----------------------------------------------------------------------------------------------------------------

def to_rgba8(rgba: np.ndarray) -> np.ndarray:
    """Rounds to 8-bit RGBA; fully transparent pixels become transparent black."""
    out = np.round(np.clip(rgba, 0.0, 1.0) * 255.0).astype(np.uint8)
    out[out[..., 3] == 0, :3] = 0
    return out


def to_unit8(values: np.ndarray) -> np.ndarray:
    return np.round(np.clip(values, 0.0, 1.0) * 255.0).astype(np.uint8)


def png_bytes(image: Image.Image, comment: str) -> bytes:
    """Encodes a PNG the one way the pipeline does: no metadata carried from a source, one Comment chunk, the
    strongest lossless compression Pillow's encoder offers (level 9 with its optimizer). Pillow gives the same bytes
    every time, so `build_look.py --check` can rebuild a look byte for byte."""
    image = image.copy()
    image.info = {}
    info = PngInfo()
    info.add_text("Comment", comment)
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", pnginfo=info, optimize=True, compress_level=9)
    return buffer.getvalue()


def write_png(image: Image.Image, path: Path, comment: str) -> str:
    """Writes a PNG and returns its SHA-256."""
    data = png_bytes(image, comment)
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return sha256_bytes(data)


JPEG_QUALITY = 92


def jpeg_bytes(image: Image.Image, comment: str, quality: int = JPEG_QUALITY) -> bytes:
    """Encodes an opaque picture as a JPEG the one way the pipeline does: baseline, full-resolution color (no chroma
    subsampling), no metadata carried from a source, one comment. Pillow's encoder gives the same bytes every time."""
    image = image.convert("RGB")
    image.info = {}
    buffer = io.BytesIO()
    image.save(buffer, format="JPEG", quality=quality, subsampling=0, optimize=False, progressive=False,
               comment=comment.encode("utf-8"))
    return buffer.getvalue()


def write_jpeg(image: Image.Image, path: Path, comment: str, quality: int = JPEG_QUALITY) -> str:
    """Writes a JPEG and returns its SHA-256."""
    data = jpeg_bytes(image, comment, quality)
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return sha256_bytes(data)


def art_comment(source_sha256: str, operation: str) -> str:
    return f"Baffleword art, AI-assisted. {operation} by tools/art-pipeline from source sha256:{source_sha256}"


# ----------------------------------------------------------------------------------------------------------------
# Resampling
# ----------------------------------------------------------------------------------------------------------------

def float_plane(plane: np.ndarray) -> Image.Image:
    return Image.fromarray(np.ascontiguousarray(plane, dtype=np.float32))


def resize_plane(plane: np.ndarray | Image.Image, size: tuple[int, int],
                 box: tuple[float, float, float, float] | None = None,
                 resample: Image.Resampling = LANCZOS) -> np.ndarray:
    """Resamples one channel in 32-bit float. With a box, the filter still reads the pixels around the box."""
    image = plane if isinstance(plane, Image.Image) else float_plane(plane)
    return np.asarray(image.resize(size, resample, box=box), dtype=np.float64)


def premultiply(rgba: np.ndarray) -> np.ndarray:
    out = rgba.copy()
    out[..., :3] *= rgba[..., 3:4]
    return out


def unpremultiply(premultiplied: np.ndarray) -> np.ndarray:
    """Back to straight alpha. Clips the filter's overshoot first, so color never exceeds its alpha."""
    alpha = np.clip(premultiplied[..., 3], 0.0, 1.0)
    colour = np.clip(premultiplied[..., :3], 0.0, alpha[..., None])
    solid = alpha > ALPHA_EPS
    safe = np.where(solid, alpha, 1.0)[..., None]
    straight = np.where(solid[..., None], colour / safe, 0.0)
    return np.dstack([straight, alpha])


def resize_rgba(rgba: np.ndarray, size: tuple[int, int]) -> np.ndarray:
    """Resizes straight-alpha RGBA through premultiplied alpha (LANCZOS, 32-bit float): no dark fringes."""
    premultiplied = premultiply(rgba)
    planes = [resize_plane(premultiplied[..., c], size) for c in range(4)]
    return unpremultiply(np.dstack(planes))


def widescreen_title(room: str, width: int, height: int) -> bool:
    """Match the desktop look reader's widescreen title framing."""
    return room == "title" and height > 0 and abs(width / height - 16 / 9) < 0.02


def resize_rgb8(image: Image.Image, size: tuple[int, int]) -> Image.Image:
    """Resizes an opaque 8-bit RGB image (scenes) with LANCZOS."""
    image = image.convert("RGB")
    return image.copy() if image.size == size else image.resize(size, LANCZOS)


def resize_grey(values: np.ndarray, size: tuple[int, int]) -> np.ndarray:
    """Resizes a float map (depth) with bicubic filtering, as the depth model's own post-processing does."""
    if values.shape[1::-1] == size:
        return values.copy()
    return np.clip(resize_plane(values, size, resample=Image.Resampling.BICUBIC), 0.0, 1.0)


# ----------------------------------------------------------------------------------------------------------------
# 9-slice fitting
# ----------------------------------------------------------------------------------------------------------------

@dataclass(frozen=True)
class FitPlan:
    """How the art inside `bbox` maps onto a size x size frame with 9-slice insets.

    The corners keep their shape: they are scaled by `scale` across and down alike. The edges and the center take up
    the rest, so when the art's shape differs from the frame's (ChatGPT draws a 2:1 button at about 3:1), only the
    middle bands are squeezed or stretched, which is exactly what the game does with them at run time.
    """

    bbox: tuple[float, float, float, float]
    size: tuple[int, int]
    insets: tuple[int, int, int, int]
    scale: float
    xs: tuple[float, float, float, float]
    ys: tuple[float, float, float, float]
    tx: tuple[int, int, int, int]
    ty: tuple[int, int, int, int]

    @property
    def middle_scale(self) -> tuple[float, float]:
        across = (self.tx[2] - self.tx[1]) / (self.xs[2] - self.xs[1])
        down = (self.ty[2] - self.ty[1]) / (self.ys[2] - self.ys[1])
        return across, down

    @property
    def squeeze(self) -> tuple[float, float]:
        """The middle bands' scale against the corners' (1 is the same; below 1 is squeezed)."""
        across, down = self.middle_scale
        return across / self.scale, down / self.scale

    @property
    def shape_mismatch(self) -> float:
        """How much wider (positive) or taller (negative) the art is than the frame, as a share."""
        x0, y0, x1, y1 = self.bbox
        return ((x1 - x0) / (y1 - y0)) / (self.size[0] / self.size[1]) - 1.0


def plan_fit(bbox: tuple[float, float, float, float], size: tuple[int, int],
             insets: tuple[int, int, int, int]) -> FitPlan:
    x0, y0, x1, y1 = bbox
    width, height = size
    left, top, right, bottom = insets
    if min(insets) < 0 or left + right >= width or top + bottom >= height:
        raise ArtError(f"insets {list(insets)} leave no center in a {width} x {height} frame")
    art_width, art_height = x1 - x0, y1 - y0
    if art_width <= 0 or art_height <= 0:
        raise ArtError("the art is empty")
    # The larger of the two scales keeps both pairs of corners inside the art: (left + right) / scale < art width.
    scale = max(width / art_width, height / art_height)
    xs = (x0, x0 + left / scale, x1 - right / scale, x1)
    ys = (y0, y0 + top / scale, y1 - bottom / scale, y1)
    return FitPlan((x0, y0, x1, y1), (width, height), (left, top, right, bottom), scale, xs, ys,
                   (0, left, width - right, width), (0, top, height - bottom, height))


def fit_nine_slice(rgba: np.ndarray, plan: FitPlan) -> np.ndarray:
    """Resamples the art onto the frame region by region (premultiplied, LANCZOS, 32-bit float).

    Each region's filter reads the pixels beyond its box, so the regions join without seams; when the art has the
    frame's shape, the result is the same as one plain resize.
    """
    width, height = plan.size
    premultiplied = premultiply(rgba)
    planes = [float_plane(premultiplied[..., c]) for c in range(4)]
    out = np.zeros((height, width, 4))
    for j in range(3):
        for i in range(3):
            w = plan.tx[i + 1] - plan.tx[i]
            h = plan.ty[j + 1] - plan.ty[j]
            if w <= 0 or h <= 0:
                continue
            box = (plan.xs[i], plan.ys[j], plan.xs[i + 1], plan.ys[j + 1])
            for c, plane in enumerate(planes):
                out[plan.ty[j]:plan.ty[j + 1], plan.tx[i]:plan.tx[i + 1], c] = resize_plane(plane, (w, h), box)
    return unpremultiply(out)


# ----------------------------------------------------------------------------------------------------------------
# Backgrounds
# ----------------------------------------------------------------------------------------------------------------

@dataclass(frozen=True)
class Background:
    """What surrounds the art: real transparency, a painted checkerboard, a flat color, or opaque content."""

    kind: str
    color: tuple[float, float, float] | None = None
    cell: int | None = None
    floor: float = ALPHA_FLOOR
    haze: bool = False

    def describe(self) -> str:
        if self.kind == "transparent":
            return f"near-transparent (alpha up to {round(self.floor * 255)}/255)" if self.haze else "transparent"
        if self.kind == "checkerboard":
            return f"a painted checkerboard ({self.cell} px squares)"
        if self.kind == "flat":
            return f"a flat color {hex_rgb(self.color)}"
        return "opaque"


def hex_rgb(color: tuple[float, float, float] | np.ndarray | None) -> str:
    if color is None:
        return "none"
    return "#" + "".join(f"{int(round(float(c) * 255)):02X}" for c in color)


def parse_rgb(text: str) -> tuple[float, float, float]:
    match = re.fullmatch(r"#?([0-9A-Fa-f]{6})", text.strip())
    if not match:
        raise ArtError(f"'{text}' is not a color; write #RRGGBB")
    value = match.group(1)
    return tuple(int(value[i:i + 2], 16) / 255 for i in (0, 2, 4))


def border_pixels(values: np.ndarray, width: int) -> np.ndarray:
    """The pixels of the outer band (top, bottom, left and right strips), flattened to N x channels."""
    width = max(1, min(width, values.shape[0] // 2, values.shape[1] // 2))
    strips = [values[:width], values[-width:], values[:, :width], values[:, -width:]]
    channels = values.shape[2:] if values.ndim == 3 else ()
    return np.concatenate([strip.reshape(-1, *channels) for strip in strips])


def two_means(values: np.ndarray) -> tuple[float, float]:
    """The two cluster centers of 1-D values (k-means with k = 2)."""
    low, high = (float(v) for v in np.percentile(values, [10, 90]))
    for _ in range(12):
        middle = (low + high) / 2
        below, above = values[values <= middle], values[values > middle]
        if below.size == 0 or above.size == 0:
            break
        low, high = float(below.mean()), float(above.mean())
    return low, high


def strip_cell(strip: np.ndarray) -> int | None:
    """The square size of a two-tone checkerboard in a strip whose rows run along the image edge, or None."""
    luma = strip @ LUMA
    saturation = strip.max(axis=-1) - strip.min(axis=-1)
    if np.median(saturation) > 0.08:
        return None
    low, high = two_means(luma.ravel())
    if not 0.02 <= high - low <= 0.5:
        return None
    tolerance = max(0.25 * (high - low), 0.01)
    if (np.minimum(np.abs(luma - low), np.abs(luma - high)) <= tolerance).mean() < 0.85:
        return None
    binary = luma > (low + high) / 2
    runs: list[int] = []
    for row in binary:
        changes = np.flatnonzero(row[1:] != row[:-1]) + 1
        if changes.size >= 3:
            runs.extend(np.diff(changes).tolist())    # whole squares only: not the partial first and last run
    if len(runs) < 6:
        return None
    lengths = np.asarray(runs, dtype=np.float64)
    cell = float(np.median(lengths))
    if cell < 3 or (np.abs(lengths - cell) <= max(1.0, 0.2 * cell)).mean() < 0.8:
        return None
    size = int(round(cell))
    if binary.shape[0] > size and (binary[:-size] != binary[size:]).mean() < 0.8:
        return None    # stripes, not squares: the next row of squares must be the inverse
    return size


def checkerboard_cell(rgb: np.ndarray) -> int | None:
    """Detects a painted 'transparency' checkerboard around the art: two grays in regular squares."""
    height, width = rgb.shape[:2]
    band = max(24, round(0.08 * min(height, width)))
    band = min(band, height // 2, width // 2)
    if band < 6:
        return None
    strips = [rgb[:band], rgb[-band:], rgb[:, :band].transpose(1, 0, 2), rgb[:, -band:].transpose(1, 0, 2)]
    cells = [cell for cell in (strip_cell(strip) for strip in strips) if cell]
    if len(cells) >= 2 and max(cells) - min(cells) <= max(1, 0.15 * min(cells)):
        return int(round(float(np.median(cells))))
    return None


def flat_color(rgb: np.ndarray) -> tuple[float, float, float] | None:
    """The color of a flat background around the art, or None."""
    band = max(2, round(0.03 * min(rgb.shape[:2])))
    pixels = border_pixels(rgb, band)
    median = np.median(pixels, axis=0)
    close = (np.abs(pixels - median).max(axis=1) <= FLAT_TOLERANCE).mean()
    return tuple(float(c) for c in median) if close >= FLAT_SHARE else None


def classify_background(rgba: np.ndarray, floor: float = ALPHA_FLOOR) -> Background:
    alpha = rgba[..., 3]
    if (alpha < NEAR_TRANSPARENT).mean() >= MIN_TRANSPARENT_SHARE:
        border = border_pixels(alpha, max(1, round(0.02 * min(alpha.shape))))
        faint = border[border < NEAR_TRANSPARENT]
        if faint.size >= 0.5 * border.size and np.median(faint) > 0:
            # The background isn't clear but a faint haze (alpha a little above 0): it is background too. Art that
            # touches the border (a circle meets it at four points) is not counted: only faint pixels are.
            haze = float(np.percentile(faint, 99)) + ALPHA_EPS
            if haze > floor:
                return Background("transparent", floor=haze, haze=True)
        return Background("transparent", floor=floor)
    rgb = rgba[..., :3]
    cell = checkerboard_cell(rgb)
    if cell:
        return Background("checkerboard", cell=cell)
    color = flat_color(rgb)
    if color is not None:
        return Background("flat", color=color)
    return Background("opaque")


def grow(mask: np.ndarray) -> np.ndarray:
    """One step of 4-neighbour dilation."""
    grown = mask.copy()
    grown[1:] |= mask[:-1]
    grown[:-1] |= mask[1:]
    grown[:, 1:] |= mask[:, :-1]
    grown[:, :-1] |= mask[:, 1:]
    return grown


def flood(seed: np.ndarray, allowed: np.ndarray) -> np.ndarray:
    """The allowed pixels connected (4-neighbour) to the seed."""
    region = seed & allowed
    while True:
        before = region
        for _ in range(16):
            region = grow(region) & allowed
        if np.array_equal(region, before):
            return region


NEIGHBOURS = ((-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1))


def shifted(values: np.ndarray, dy: int, dx: int) -> np.ndarray:
    """The array moved by (dy, dx), with zeros where nothing moves in."""
    out = np.zeros_like(values)
    height, width = values.shape[:2]
    out[max(dy, 0):height + min(dy, 0), max(dx, 0):width + min(dx, 0)] = \
        values[max(-dy, 0):height + min(-dy, 0), max(-dx, 0):width + min(-dx, 0)]
    return out


def spread_colour(colour: np.ndarray, known: np.ndarray, region: np.ndarray, steps: int) -> tuple[np.ndarray, np.ndarray]:
    """Fills the region's pixels with the mean color of their known neighbors, one ring per step."""
    colour, known = colour.copy(), known.copy()
    for _ in range(steps):
        missing = region & ~known
        if not missing.any():
            break
        total, count = np.zeros_like(colour), np.zeros(known.shape)
        for dy, dx in NEIGHBOURS:
            neighbour = shifted(known, dy, dx)
            total += shifted(colour, dy, dx) * neighbour[..., None]
            count += neighbour
        fill = missing & (count > 0)
        colour[fill] = total[fill] / count[fill][..., None]
        known |= fill
    return colour, known


def key_out(rgba: np.ndarray, key: tuple[float, float, float], tolerance: float = KEY_TOLERANCE,
            softness: float = KEY_SOFTNESS) -> np.ndarray:
    """Turns a flat background color into transparency.

    Only key-coloured pixels connected to the image border become background, so a highlight inside the art that
    happens to match the key stays. The soft edge is matted: the art's own color is spread out from its solid
    inside, each edge pixel's alpha is its position on the line from the key color to that art color
    (observed = alpha * art + (1 - alpha) * key), and its color is unmixed from the key, so no halo of the old
    background is left. Where the art's color is too close to the key to measure, alpha comes from the distance to
    the key instead. Keying works best with a key color far from every color on the art's edge.
    """
    rgb = rgba[..., :3]
    key_rgb = np.asarray(key, dtype=np.float64)
    distance = np.abs(rgb - key_rgb).max(axis=-1)
    core = distance <= tolerance
    seed = np.zeros_like(core)
    seed[0], seed[-1], seed[:, 0], seed[:, -1] = core[0], core[-1], core[:, 0], core[:, -1]
    background = flood(seed, core)
    if not background.any():
        raise ArtError(f"the key color {hex_rgb(key)} does not touch the image border")
    near = background.copy()
    for _ in range(KEY_EDGE_PIXELS):
        near = grow(near)
    edge = near & ~background
    solid = ~near
    art, found = spread_colour(np.where(solid[..., None], rgb, 0.0), solid, edge, KEY_EDGE_PIXELS + 1)
    toward = art - key_rgb
    reach = (toward ** 2).sum(axis=-1)
    projected = ((rgb - key_rgb) * toward).sum(axis=-1) / np.maximum(reach, 1e-9)
    measurable = found & (reach >= (2 * tolerance) ** 2)
    ramp = smoothstep(tolerance, tolerance + softness, distance)
    alpha = np.ones(distance.shape)
    alpha[background] = 0.0
    alpha[edge] = np.where(measurable, np.clip(projected, 0.0, 1.0), ramp)[edge]
    a = alpha[..., None]
    colour = np.where(a > ALPHA_EPS, (rgb - (1 - a) * key_rgb) / np.maximum(a, ALPHA_EPS), 0.0)
    return np.dstack([np.clip(colour, 0.0, 1.0), alpha * rgba[..., 3]])


def alpha_bbox(alpha: np.ndarray, floor: float) -> tuple[int, int, int, int]:
    ys, xs = np.nonzero(alpha > floor)
    if ys.size == 0:
        raise ArtError("the image has no visible pixels")
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def lift_plateau(alpha: np.ndarray) -> tuple[np.ndarray, int | None]:
    """Makes a near-opaque body opaque: a body whose alpha sits on one level from 240 to 254 becomes 255.

    The whole alpha channel is scaled by 255 / level, so soft edges and glows keep their shape.
    """
    solid = alpha[alpha >= 0.5]
    if solid.size < 0.02 * alpha.size:
        return alpha, None
    counts = np.bincount(np.round(solid * 255).astype(np.int64), minlength=256)
    level = int(counts.argmax())
    if not PLATEAU_MIN <= level < 255:
        return alpha, None
    if counts[max(0, level - 2):level + 3].sum() < PLATEAU_SHARE * solid.size or counts[255] > 0.05 * solid.size:
        return alpha, None
    return np.clip(alpha * (255.0 / level), 0.0, 1.0), level


@dataclass
class Prepared:
    """Art ready to fit: straight RGBA with its background cleared, and where the art is."""

    rgba: np.ndarray
    bbox: tuple[int, int, int, int]
    background: Background
    notes: list[str] = field(default_factory=list)


def prepare_art(rgba: np.ndarray, key: str | None = None, opaque: bool = False,
                floor: float = ALPHA_FLOOR) -> Prepared:
    """Finds the art in a raw generation: checks its background, keys out a flat color on request, lifts a
    near-opaque body to opaque, clears the background and finds the art's bounding box."""
    background = classify_background(rgba, floor)
    notes: list[str] = []
    rgba = rgba.copy()
    trim, clear = True, False
    if background.kind == "transparent":
        if key is not None:
            notes.append("the image has real transparency, so --key is ignored")
        clear = background.haze
        floor = background.floor
        if clear:
            notes.append(f"cleared a near-transparent background (alpha up to {round(floor * 255)}/255)")
    elif background.kind == "checkerboard":
        raise ArtError(f"the background is {background.describe()}, painted in, not transparency. Regenerate the "
                       "piece on a transparent background (a PNG with an alpha channel); a painted checkerboard "
                       "can't be keyed out cleanly.")
    elif key is not None:
        if key == "auto":
            if background.kind != "flat":
                raise ArtError("--key auto needs a flat background color, and this background isn't one; "
                               "name the color with --key #RRGGBB")
            color = background.color
        else:
            color = parse_rgb(key)
        rgba = key_out(rgba, color)
        notes.append(f"keyed out {hex_rgb(color)}")
    elif opaque:
        trim = False
        notes.append("kept opaque to its edges (--opaque)")
    elif background.kind == "flat":
        raise ArtError(f"the background is {background.describe()}, not transparency. Key it out with --key auto "
                       f"(or --key {hex_rgb(background.color)}), or regenerate the piece on a transparent background.")
    else:
        raise ArtError("the image is opaque to its edges: there is no transparent background, and the edge is "
                       "neither one flat color nor a checkerboard. Regenerate the piece on a transparent "
                       "background; if it really is a solid rectangle, pass --opaque.")
    alpha, level = lift_plateau(rgba[..., 3])
    if level is not None:
        rgba[..., 3] = alpha
        notes.append(f"the body's alpha sat at {level}/255; lifted to opaque")
    if clear:
        rgba[rgba[..., 3] <= floor] = 0.0
    # The art's box ignores pixels at or below the floor; a clean background keeps its soft edges untouched.
    bbox = alpha_bbox(rgba[..., 3], floor) if trim else (0, 0, rgba.shape[1], rgba.shape[0])
    return Prepared(rgba, bbox, background, notes)


# ----------------------------------------------------------------------------------------------------------------
# 9-slice checks
# ----------------------------------------------------------------------------------------------------------------

CORNERS = ("top-left corner", "top-right corner", "bottom-left corner", "bottom-right corner")
EDGES = ("top edge", "bottom edge", "left edge", "right edge")


def frame_regions(size: tuple[int, int], insets: tuple[int, int, int, int]) -> dict[str, tuple[int, int, int, int]]:
    """The nine regions of a frame as x0, y0, x1, y1."""
    width, height = size
    left, top, right, bottom = insets
    xs, ys = (0, left, width - right, width), (0, top, height - bottom, height)
    return {
        "top-left corner": (xs[0], ys[0], xs[1], ys[1]), "top edge": (xs[1], ys[0], xs[2], ys[1]),
        "top-right corner": (xs[2], ys[0], xs[3], ys[1]), "left edge": (xs[0], ys[1], xs[1], ys[2]),
        "center": (xs[1], ys[1], xs[2], ys[2]), "right edge": (xs[2], ys[1], xs[3], ys[2]),
        "bottom-left corner": (xs[0], ys[2], xs[1], ys[3]), "bottom edge": (xs[1], ys[2], xs[2], ys[3]),
        "bottom-right corner": (xs[2], ys[2], xs[3], ys[3]),
    }


def run_variation(band: np.ndarray, axis: int) -> float:
    """How much detail a band has along its run.

    Smooth shading along an edge stretches cleanly, so each pixel's trend along the run is fitted with a quadratic
    and only what the fit can't follow counts: an ornament, a rivet, a texture. The result is the 98th percentile of
    the slices' mean residual, so a short ornament shows even on a long edge.
    """
    slices = np.moveaxis(band, axis, 0)
    length = slices.shape[0]
    if length < 4:
        return 0.0
    values = slices.reshape(length, -1)
    t = np.linspace(-1.0, 1.0, length)
    basis = np.stack([np.ones(length), t, t * t], axis=1)
    coefficients, *_ = np.linalg.lstsq(basis, values, rcond=None)
    residual = np.abs(values - basis @ coefficients).mean(axis=1)
    return float(np.percentile(residual, STRETCH_PERCENTILE))


def wrap_step(region: np.ndarray, axis: int) -> tuple[float, float]:
    """The step where a tiled region meets its own copy, and its typical step between neighboring slices."""
    first, last = np.take(region, 0, axis=axis), np.take(region, -1, axis=axis)
    others = tuple(i for i in range(region.ndim) if i != axis)
    steps = np.abs(np.diff(region, axis=axis)).mean(axis=others)
    return float(np.abs(first - last).mean()), float(np.median(steps)) if steps.size else 0.0


def detail(region: np.ndarray) -> float:
    """The mean step between neighboring pixels: near 0 for flat or gently shaded fills, high for texture."""
    across = np.abs(np.diff(region, axis=1)).mean() if region.shape[1] > 1 else 0.0
    down = np.abs(np.diff(region, axis=0)).mean() if region.shape[0] > 1 else 0.0
    return float((across + down) / 2)


@dataclass
class FrameCheck:
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    metrics: dict[str, float] = field(default_factory=dict)


def check_frame(rgba: np.ndarray, insets: tuple[int, int, int, int], edges: str = "stretch",
                center: str = "stretch") -> FrameCheck:
    """Checks a fitted frame against its 9-slice insets.

    Errors: insets that leave no center, or a corner or edge region the art doesn't reach (it would draw nothing).
    Warnings: a stretched edge or center with detail along its run (it smears when the frame grows), or a tiled one
    whose ends don't meet (a seam every repeat).
    """
    result = FrameCheck()
    height, width = rgba.shape[:2]
    left, top, right, bottom = insets
    if min(insets) < 0 or left + right >= width or top + bottom >= height:
        result.errors.append(f"insets {list(insets)} leave no center in the {width} x {height} image")
        return result
    premultiplied = premultiply(rgba)
    regions = frame_regions((width, height), insets)
    for name in CORNERS + EDGES:
        x0, y0, x1, y1 = regions[name]
        if x1 <= x0 or y1 <= y0:
            continue
        coverage = float((rgba[y0:y1, x0:x1, 3] >= 0.5).mean())
        result.metrics[f"{name} coverage"] = round(coverage, 4)
        if coverage < MIN_COVERAGE:
            result.errors.append(f"the {name} ({x0}..{x1} x {y0}..{y1}) is empty ({coverage:.0%} solid): the art "
                                 "doesn't reach it; trim the art or shrink the insets")
    for name, axis in (("top edge", 1), ("bottom edge", 1), ("left edge", 0), ("right edge", 0)):
        x0, y0, x1, y1 = regions[name]
        band = premultiplied[y0:y1, x0:x1]
        if band.shape[0] < 2 or band.shape[1] < 2:
            continue
        if edges == "tile":
            step, typical = wrap_step(band, axis)
            result.metrics[f"{name} seam"] = round(step, 4)
            if step > SEAM_LIMIT and step > SEAM_RATIO * typical:
                result.warnings.append(f"the {name} doesn't tile: its ends differ by {step:.3f} (typical step "
                                       f"{typical:.3f}), so every repeat shows a seam")
        else:
            variation = run_variation(band, axis)
            result.metrics[f"{name} variation"] = round(variation, 4)
            if variation > STRETCH_LIMIT:
                result.warnings.append(f"the {name} changes along its length ({variation:.3f}); stretched, the "
                                       "detail smears. Keep ornaments inside the corners, or tile the edges.")
    x0, y0, x1, y1 = regions["center"]
    centre = premultiplied[y0:y1, x0:x1]
    if center == "tile":
        for axis, way in ((1, "across"), (0, "down")):
            if centre.shape[axis] < 2:
                continue
            step, typical = wrap_step(centre, axis)
            result.metrics[f"center seam {way}"] = round(step, 4)
            if step > SEAM_LIMIT and step > SEAM_RATIO * typical:
                result.warnings.append(f"the center doesn't tile {way}: its ends differ by {step:.3f} (typical step "
                                       f"{typical:.3f}), so every repeat shows a seam")
    elif centre.size:
        amount = detail(centre)
        result.metrics["center detail"] = round(amount, 4)
        if amount > DETAIL_LIMIT:
            result.warnings.append(f"the center has texture ({amount:.3f} mean step); stretched, it smears. A plain "
                                   "or gently shaded center stretches cleanly, or tile a seamless texture.")
    return result


def seamless_tiles(rgba: np.ndarray, insets: tuple[int, int, int, int], edges: str = "stretch",
                   center: str = "stretch") -> np.ndarray:
    """Makes a fitted frame's tiled pieces meet themselves.

    In each tiled edge, and in a tiled center along each way it tiles, the difference between the piece's first and
    last slice (premultiplied, slice by slice across the piece) is spread linearly along it, so its last slice leads
    into its first as two neighbors do: a texture or the ends of ruled lines that drift a little across a piece no
    longer leave a seam every repeat. A slice moves by less than that difference, and the less the nearer it is to the
    piece's start; the corners and stretched pieces are untouched.
    """
    height, width = rgba.shape[:2]
    premultiplied = premultiply(rgba)
    regions = frame_regions((width, height), tuple(insets))

    def spread(region: tuple[int, int, int, int], axis: int) -> None:
        x0, y0, x1, y1 = region
        piece = premultiplied[y0:y1, x0:x1]
        length = piece.shape[axis]
        if length < 2 or piece.shape[1 - axis] < 1:
            return
        jump = np.take(piece, [0], axis=axis) - np.take(piece, [-1], axis=axis)
        ramp = (np.arange(length) / length).reshape((-1, 1, 1) if axis == 0 else (1, -1, 1))
        piece += jump * ramp

    if edges == "tile":
        for name, axis in (("top edge", 1), ("bottom edge", 1), ("left edge", 0), ("right edge", 0)):
            spread(regions[name], axis)
    if center == "tile":
        spread(regions["center"], 1)
        spread(regions["center"], 0)
    premultiplied = np.clip(premultiplied, 0.0, 1.0)
    premultiplied[..., :3] = np.minimum(premultiplied[..., :3], premultiplied[..., 3:4])
    return unpremultiply(premultiplied)


# ----------------------------------------------------------------------------------------------------------------
# Grades
# ----------------------------------------------------------------------------------------------------------------

@dataclass(frozen=True)
class Grade:
    """A color grade in linear light: exposure, warmer highlights, deeper shadows, saturation, and optionally a soft
    luminance ceiling (luminance above `ceiling` keeps only `ceiling_slope` of its excess)."""

    name: str
    exposure: float
    highlight_gain: tuple[float, float, float]
    highlight_start: float
    shadow_depth: float
    shadow_end: float
    saturation: float
    ceiling: float | None = None
    ceiling_slope: float = 0.0


def load_grades(path: Path | None = None) -> dict[str, Grade]:
    path = Path(path) if path else GRADES_FILE
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise ArtError(f"cannot read the grades file {path}: {error}") from error
    grades = {}
    for name, preset in data.get("presets", {}).items():
        try:
            ceiling = preset.get("ceiling")
            grades[name] = Grade(name, float(preset["exposure"]), tuple(float(g) for g in preset["highlightGain"]),
                                 float(preset["highlightStart"]), float(preset["shadowDepth"]),
                                 float(preset["shadowEnd"]), float(preset["saturation"]),
                                 None if ceiling is None else float(ceiling), float(preset.get("ceilingSlope", 0.0)))
        except (KeyError, TypeError, ValueError) as error:
            raise ArtError(f"the grade '{name}' in {path} is incomplete: {error}") from error
    return grades


def find_grade(name: str, path: Path | None = None) -> Grade:
    grades = load_grades(path)
    if name not in grades:
        raise ArtError(f"no grade named '{name}' (known: {', '.join(sorted(grades))})")
    return grades[name]


def srgb_to_linear(c: np.ndarray) -> np.ndarray:
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(c: np.ndarray) -> np.ndarray:
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def interior_mask(alpha: np.ndarray, inset: int, feather: int = 2) -> np.ndarray:
    """A soft mask (0 to 1) of the pixels at least `inset` pixels inside a frame's solid outline (alpha 0.5 and up)
    and inside the picture's own edges, which a rim runs along: the part inside its rim. The edge of the mask is
    feathered over `feather` pixels."""
    inside = np.pad(alpha >= 0.5, 1, constant_values=False)
    for _ in range(max(0, inset)):
        inside = ~grow(~inside)
    mask = inside[1:-1, 1:-1].astype(np.float64)
    for _ in range(max(0, feather)):
        padded = np.pad(mask, 1, mode="edge")
        mask = sum(padded[1 + dy:padded.shape[0] - 1 + dy, 1 + dx:padded.shape[1] - 1 + dx]
                   for dy in (-1, 0, 1) for dx in (-1, 0, 1)) / 9.0
    return mask


def grade_interior(rgba: np.ndarray, grade: "Grade", inset: int) -> np.ndarray:
    """Grades only the part of a frame inside its rim (see interior_mask); the rim, corners and alpha are untouched."""
    mask = interior_mask(rgba[..., 3], inset)[..., None]
    graded = apply_grade(rgba, grade)
    out = rgba.copy()
    out[..., :3] = rgba[..., :3] * (1.0 - mask) + graded[..., :3] * mask
    return out


def apply_grade(rgba: np.ndarray, grade: Grade) -> np.ndarray:
    """Grades straight RGBA (or RGB); alpha is untouched.

    In linear light: the exposure scales everything by 2^exposure; highlights (by the original luminance, from
    highlight_start up) are multiplied toward highlight_gain; shadows (below shadow_end) are pulled down by up to
    shadow_depth; then saturation scales the color around its luminance; last, a ceiling (when set) compresses
    luminance above it to ceiling_slope of its excess, keeping the hue.
    """
    linear = srgb_to_linear(rgba[..., :3])
    luminance = linear @ LUMA
    linear = linear * (2.0 ** grade.exposure)
    warmth = smoothstep(grade.highlight_start, 1.0, luminance)[..., None]
    linear = linear * (1.0 + (np.asarray(grade.highlight_gain) - 1.0) * warmth)
    shade = 1.0 - grade.shadow_depth * (1.0 - smoothstep(0.0, grade.shadow_end, luminance))
    linear = linear * shade[..., None]
    grey = (linear @ LUMA)[..., None]
    linear = grey + (linear - grey) * grade.saturation
    if grade.ceiling is not None:
        level = np.maximum(linear @ LUMA, 1e-9)
        capped = np.where(level > grade.ceiling, grade.ceiling + (level - grade.ceiling) * grade.ceiling_slope, level)
        linear = linear * (capped / level)[..., None]
    out = rgba.copy()
    out[..., :3] = linear_to_srgb(np.clip(linear, 0.0, 1.0))
    return out


# ----------------------------------------------------------------------------------------------------------------
# Title sprites
# ----------------------------------------------------------------------------------------------------------------

# A title sprite's alpha, as the art README asks: a body at 240 or more is opaque (the generator writes 252-253), below
# 16 is clear (a faint halo), and glass in between keeps its partial alpha. The art's box is its alpha-16 box.
SPRITE_OPAQUE = 240 / 255
SPRITE_CLEAR = 16 / 255
# The footprint is measured on the solid pixels of the sprite's lowest 6%.
FOOTPRINT_BAND = 0.06


def clean_sprite_alpha(rgba: np.ndarray) -> np.ndarray:
    """Snaps a near-opaque body to opaque and clears the faint halo; color under clear pixels becomes black."""
    out = rgba.copy()
    alpha = out[..., 3]
    alpha = np.where(alpha >= SPRITE_OPAQUE - 1e-9, 1.0, alpha)
    alpha = np.where(alpha < SPRITE_CLEAR - 1e-9, 0.0, alpha)
    out[..., 3] = alpha
    out[alpha == 0.0, :3] = 0.0
    return out


def sprite_bbox(rgba: np.ndarray) -> tuple[int, int, int, int]:
    """The box of a cleaned sprite's visible pixels (alpha 16 and up): x0, y0, x1, y1."""
    return alpha_bbox(rgba[..., 3], SPRITE_CLEAR - 0.5 / 255)


def cut_sprite(rgba: np.ndarray, bbox: tuple[int, int, int, int], size: tuple[int, int]) -> np.ndarray:
    """Crops a cleaned sprite to a box and resamples it to a size (premultiplied LANCZOS, so no dark fringes)."""
    x0, y0, x1, y1 = bbox
    return resize_rgba(rgba[y0:y1, x0:x1], size)


def glow_mask(rgba: np.ndarray) -> np.ndarray:
    """A soft mask (0 to 1) of a sprite's glowing pixels: bright, saturated red-orange to yellow, like lava, a flame or
    sparks. A grade blended through it leaves the glow as it is and darkens the rest."""
    rgb = rgba[..., :3]
    high = rgb.max(axis=-1)
    low = rgb.min(axis=-1)
    saturation = np.where(high > 0, (high - low) / np.maximum(high, 1e-9), 0.0)
    red, green, blue = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    warm = (red >= green) & (green >= blue)                 # hue from red (0) to yellow (60 degrees)
    return np.where(warm, smoothstep(0.45, 0.7, saturation) * smoothstep(0.55, 0.85, high), 0.0)


def footprint_width(rgba: np.ndarray) -> float:
    """The width, in the sprite's pixels, of what it stands on: its solid pixels in its lowest rows."""
    solid = rgba[..., 3] >= 0.5
    rows = np.flatnonzero(solid.any(axis=1))
    if rows.size == 0:
        raise ArtError("the sprite has no solid pixels")
    bottom = int(rows.max()) + 1
    top = max(0, bottom - max(1, round(FOOTPRINT_BAND * rgba.shape[0])))
    columns = np.flatnonzero(solid[top:bottom].any(axis=0))
    return float(columns.max() - columns.min() + 1)


# ----------------------------------------------------------------------------------------------------------------
# The look format, read from the app's sources
# ----------------------------------------------------------------------------------------------------------------

def _source_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8")
    except OSError as error:
        raise ArtError(f"cannot read the look format from the app's source {path}: {error}") from error


def _enum_members(file: str | Path, enum: str) -> list[str]:
    """The members of a C# enum: in the app's Looks folder when file is a name, or in the file a path names."""
    path = file if isinstance(file, Path) else APP_LOOKS_SOURCE / file
    text = _source_text(path)
    match = re.search(rf"\benum\s+{enum}\s*\{{(.*?)\}}", text, re.S)
    if not match:
        raise ArtError(f"cannot find the enum {enum} in {path}")
    body = re.sub(r"//[^\n]*", "", match.group(1))
    members = [part.strip() for part in body.split(",") if part.strip()]
    if not members or not all(re.fullmatch(r"[A-Z][A-Za-z0-9]*", m) for m in members):
        raise ArtError(f"cannot read the members of {enum} in {path}")
    return members


def _camel(name: str) -> str:
    return name[0].lower() + name[1:]


def _token_list(text: str, name: str) -> list[str]:
    match = re.search(rf"\b{name}\s*\{{\s*get;\s*\}}\s*=\s*\[(.*?)\];", text, re.S)
    tokens = re.findall(r'"([A-Za-z]+)"', match.group(1)) if match else []
    if not tokens:
        raise ArtError(f"cannot read the {name} color tokens from {APP_LOOKS_SOURCE / 'LookColorTokens.cs'}")
    return tokens


@dataclass(frozen=True)
class LookFormat:
    """The names look.json uses, as the game defines them."""

    slots: tuple[str, ...]
    rooms: tuple[str, ...]
    states: tuple[str, ...]
    variants: tuple[str, ...]
    kinds: tuple[str, ...]
    fills: tuple[str, ...]
    families: tuple[str, ...]
    required_tokens: tuple[str, ...]
    optional_tokens: tuple[str, ...]
    ambient: tuple[str, ...]
    motions: tuple[str, ...] = ()
    title_effects: tuple[str, ...] = ()
    particle_motions: tuple[str, ...] = ()
    colourways: tuple[str, ...] = ()
    seasons: tuple[str, ...] = ()
    trail_tokens: tuple[str, ...] = ()


@functools.cache
def look_format() -> LookFormat:
    tokens = _source_text(APP_LOOKS_SOURCE / "LookColorTokens.cs")
    ambient = re.findall(r'\bconst\s+string\s+\w+\s*=\s*"(ambient\.[^"]+)"', _source_text(AMBIENT_SOURCE))
    if not ambient:
        raise ArtError(f"cannot read the ambient presets from {AMBIENT_SOURCE}")
    title_effects = re.findall(r'\bconst\s+string\s+\w+\s*=\s*"(title\.[^"]+)"', _source_text(TITLE_EFFECTS_SOURCE))
    if not title_effects:
        raise ArtError(f"cannot read the title effects from {TITLE_EFFECTS_SOURCE}")
    return LookFormat(
        slots=tuple(_camel(m) for m in _enum_members("LookFrameSlot.cs", "LookFrameSlot")),
        rooms=tuple(_camel(m) for m in _enum_members("LookRoom.cs", "LookRoom")),
        states=tuple(_camel(m) for m in _enum_members("FrameStateImage.cs", "FrameStateImage")),
        variants=tuple(m.lower() for m in _enum_members("LookVariant.cs", "LookVariant")),
        kinds=tuple(m.lower() for m in _enum_members("LookKind.cs", "LookKind")),
        fills=tuple(m.lower() for m in _enum_members("FrameFill.cs", "FrameFill")),
        families=tuple(_enum_members("ScapeFamily.cs", "ScapeFamily")),
        required_tokens=tuple(_token_list(tokens, "Required")),
        optional_tokens=tuple(_token_list(tokens, "Optional")),
        ambient=tuple(ambient),
        motions=tuple(m.lower() for m in _enum_members("TitleMotion.cs", "TitleMotion")),
        title_effects=tuple(title_effects),
        particle_motions=tuple(m.lower() for m in _enum_members(PARTICLE_MOTION_SOURCE, "FxParticleMotion")),
        colourways=tuple(m.lower() for m in _enum_members("CelebrationColourway.cs", "CelebrationColourway")),
        seasons=tuple(_camel(m) for m in _enum_members("LookSeason.cs", "LookSeason")),
        trail_tokens=tuple(_token_list(tokens, "Trail")),
    )


# ----------------------------------------------------------------------------------------------------------------
# Reading looks
# ----------------------------------------------------------------------------------------------------------------

def look_folder(path: Path) -> Path:
    """A look folder from a folder or its look.json."""
    path = Path(path)
    folder = path.parent if path.name == "look.json" else path
    if not (folder / "look.json").is_file():
        raise ArtError(f"{folder} has no look.json")
    return folder


def read_look_json(folder: Path) -> dict:
    try:
        return json.loads((folder / "look.json").read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise ArtError(f"cannot read {folder / 'look.json'}: {error}") from error


def variant_paths(value: object, variants: list[str]) -> dict[str, str]:
    """A look.json image entry (one path for every variant, or one per variant) as variant -> relative path."""
    if isinstance(value, str):
        return {v: value for v in variants}
    if isinstance(value, dict):
        return {v: value[v] for v in variants if isinstance(value.get(v), str)}
    return {}


@dataclass(frozen=True)
class FramePiece:
    """A frame slot's target: its pixel size, 9-slice insets, scale, fills and state art."""

    slot: str
    size: tuple[int, int]
    insets: tuple[int, int, int, int]
    scale: int
    edges: str = "stretch"
    center: str = "stretch"
    states: tuple[str, ...] = ()


def frame_pieces(look: Path) -> dict[str, FramePiece]:
    """Every frame of a look with the size of its art (read from the PNG headers)."""
    folder = look_folder(look)
    data = read_look_json(folder)
    variants = list(data.get("variants") or [])
    pieces = {}
    for slot, frame in (data.get("frames") or {}).items():
        paths = variant_paths(frame.get("image"), variants)
        if not paths:
            raise ArtError(f"{folder / 'look.json'}: the frame '{slot}' has no image")
        width, height, _, _ = png_header(folder / next(iter(paths.values())))
        pieces[slot] = FramePiece(slot, (width, height), tuple(int(i) for i in frame["insets"]),
                                  int(frame.get("scale", 1)), frame.get("edges", "stretch"),
                                  frame.get("center", "stretch"), tuple(frame.get("states", {})))
    return pieces


# ----------------------------------------------------------------------------------------------------------------
# Validating looks
# ----------------------------------------------------------------------------------------------------------------

_ID = re.compile(r"[a-z0-9]+(-[a-z0-9]+)*")
_COLOR = re.compile(r"#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})")


class LookValidator:
    """The game's look checks (LookReader.cs and LookCatalogLoader.ReadLook), plus the pipeline's own: frames are
    8-bit RGBA, scenes 8-bit RGB, depth maps 8-bit grayscale, and no frame corner or edge is empty."""

    def __init__(self, folder: Path, pipeline: bool = True) -> None:
        self.folder = Path(folder)
        self.pipeline = pipeline
        self.problems: list[str] = []
        self.format = look_format()
        self.variants: list[str] = []
        self.label = f"Look '{self.folder.name}'"

    def problem(self, sentence: str) -> None:
        self.problems.append(f"{self.label} {sentence}")

    def run(self) -> list[str]:
        file = self.folder / "look.json"
        if not file.is_file():
            self.problem("has no look.json.")
            return self.problems
        try:
            root = json.loads(file.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError) as error:
            self.problem(f"has a look.json that cannot be read as JSON: {error}")
            return self.problems
        if not isinstance(root, dict):
            self.problem("has a look.json whose root is not an object.")
            return self.problems
        if root.get("schema") != 1:
            self.problem(f"is look.json format {root.get('schema')}; the game reads format 1.")
            return self.problems
        look_id = root.get("id")
        if not isinstance(look_id, str) or not _ID.fullmatch(look_id):
            self.problem(f"has the id '{look_id}'; an id is lower-case letters and digits separated by hyphens.")
        elif look_id != self.folder.name:
            self.problem(f"has the id '{look_id}' but lives in the folder '{self.folder.name}'; they must match.")
        if not isinstance(root.get("name"), str) or not root["name"].strip():
            self.problem("needs 'name' as text.")
        kind = root.get("kind")
        if kind not in self.format.kinds:
            self.problem(f"has the kind '{kind}'; it must be one of {', '.join(self.format.kinds)}.")
        self.check_variants(root)
        self.check_styles(root, kind)
        self.check_season(root, kind)
        self.check_ambient(root)
        if "particles" in root:
            self.check_particles(root["particles"])
        if not isinstance(root.get("placeholder", False), bool):
            self.problem("has a 'placeholder' that is not true or false.")
        self.check_scene(root.get("scene"), kind)
        self.check_frames(root.get("frames"))
        self.check_colors(root.get("colors"))
        if "title" in root:
            self.check_title(root["title"], kind)
        self.check_celebration(root, kind)
        return self.problems

    @staticmethod
    def complete(kind: object) -> bool:
        """A world or a scape dresses a whole round, its results and its trophy stage, so it has every piece."""
        return kind in ("world", "scape")

    def check_season(self, root: dict, kind: object) -> None:
        if "season" not in root:
            return
        season = root["season"]
        if kind != "scape":
            self.problem(f"is a {kind} look, so it cannot have a season; only scapes are seasonal.")
        elif season not in self.format.seasons:
            self.problem(f"has the season '{season}'; a season is {', '.join(self.format.seasons)}.")
        elif root.get("defaultFor"):
            self.problem("is a seasonal scape, so it is no play style's default; its season decides when it is.")

    def check_ambient(self, root: dict) -> None:
        """A look names an ambient preset, or brings particles of its own; never both, never neither."""
        named, own = "ambient" in root, "particles" in root
        if named and own:
            self.problem("names an ambient preset and has particles of its own; a look has one or the other.")
        elif not named and not own:
            self.problem("needs 'ambient' (an ambient preset) or 'particles' (a particle sheet of its own).")
        elif named:
            ambient = root["ambient"]
            if not isinstance(ambient, str) or not ambient.strip():
                self.problem("needs 'ambient' as text.")
            elif ambient not in self.format.ambient:
                self.problem(f"names the ambient preset '{ambient}', which does not exist "
                             f"(known: {', '.join(sorted(self.format.ambient))}).")

    # -- particles (LookReader.Particles.cs) ------------------------------------------------------------------------

    def check_particles(self, particles: object) -> None:
        if not isinstance(particles, dict):
            self.problem("has particles that are not an object.")
            return
        header = self.image_set(particles.get("image"), "particle sheet")
        self.pipeline_mode(header, "particle sheet", 6)
        columns, rows = particles.get("columns"), particles.get("rows")
        count = 0
        if not all(isinstance(v, int) and not isinstance(v, bool) and 1 <= v <= MAX_SHEET_GRID for v in (columns, rows)):
            self.problem(f"needs its particle sheet's 'columns' and 'rows' as whole numbers from 1 to {MAX_SHEET_GRID}.")
        else:
            count = columns * rows
            if header is not None and (header[0] % columns or header[1] % rows):
                self.problem(f"has a {header[0]} x {header[1]} particle sheet, which doesn't divide into its {columns} x "
                             f"{rows} frames.")
        emitters = particles.get("emitters")
        if not isinstance(emitters, list) or not emitters:
            self.problem("needs its particle 'emitters' as a list of at least one emitter.")
            return
        for index, emitter in enumerate(emitters, start=1):
            self.check_emitter(emitter, f"particle emitter {index}", count)

    @staticmethod
    def _shown(value: object) -> str:
        return value if isinstance(value, str) else json.dumps(value)

    @staticmethod
    def _number(value: object) -> bool:
        return isinstance(value, (int, float)) and not isinstance(value, bool)

    def check_emitter(self, emitter: object, what: str, count: int) -> None:
        if not isinstance(emitter, dict):
            self.problem(f"has a {what} that is not an object.")
            return
        frames = emitter.get("frames")
        if not isinstance(frames, list) or not frames:
            self.problem(f"has a {what} with no frames.")
        else:
            for entry in frames:
                if isinstance(entry, list):
                    if len(entry) != 2:
                        self.problem(f"has a {what} frame pair of {len(entry)} frames; a pair is two frames that "
                                     "alternate.")
                        continue
                    for frame in entry:
                        self.check_sheet_frame(frame, what, count)
                else:
                    self.check_sheet_frame(entry, what, count)
        motion = emitter.get("motion")
        if motion not in self.format.particle_motions:
            self.problem(f"has a {what} that moves by '{self._shown(motion) if motion is not None else ''}'; a motion is "
                         f"{', '.join(self.format.particle_motions)}.")
        rate = emitter.get("rate")
        if not self._number(rate) or not 0 < rate <= MAX_EMITTER_RATE:
            self.problem(f"has a {what} rate of '{self._shown(rate) if rate is not None else ''}'; a rate is a number of "
                         f"particles a second per megapixel, above 0 and at most {MAX_EMITTER_RATE:g}.")
        size = emitter.get("size")
        if (not isinstance(size, list) or len(size) != 2 or not all(self._number(v) for v in size)
                or size[0] <= 0 or size[1] < size[0] or size[1] > MAX_EMITTER_SIZE):
            self.problem(f"has a {what} size that isn't two numbers from above 0 to {MAX_EMITTER_SIZE:g}, the smaller "
                         "first (shares of its region's shorter edge).")
        if "region" in emitter:
            box = emitter["region"]
            if (not isinstance(box, list) or len(box) != 4 or not all(self._number(v) for v in box)
                    or not all(-FRACTION_SLACK <= v <= 1 + FRACTION_SLACK for v in box) or box[2] <= 0 or box[3] <= 0
                    or box[0] + box[2] > 1 + FRACTION_SLACK or box[1] + box[3] > 1 + FRACTION_SLACK):
                self.problem(f"has a {what} region that doesn't fit inside the scene (x, y, width and height as "
                             "fractions of it).")
        if "angle" in emitter:
            angle = emitter["angle"]
            if not self._number(angle) or abs(angle) > MAX_EMITTER_ANGLE:
                self.problem(f"has a {what} angle of '{self._shown(angle)}'; an angle is degrees from "
                             f"-{MAX_EMITTER_ANGLE:g} to {MAX_EMITTER_ANGLE:g} (0 is right, 90 is down).")

    def check_sheet_frame(self, frame: object, what: str, count: int) -> None:
        if not (isinstance(frame, int) and not isinstance(frame, bool) and 1 <= frame <= count):
            self.problem(f"has a {what} frame '{self._shown(frame)}', outside its sheet's {count} frames (counted "
                         "from 1).")

    # -- celebration ------------------------------------------------------------------------------------------------

    def check_celebration(self, root: dict, kind: object) -> None:
        """How the look shows the celebration set: {"colourway": "crimson" | "gold", "glow": 0 to 1}."""
        if "celebration" not in root:
            if self.complete(kind):
                self.problem(f"is a {kind} look but has no celebration settings.")
            return
        value = root["celebration"]
        if not isinstance(value, dict):
            self.problem("has celebration settings that are not an object.")
            return
        colourway = value.get("colourway")
        if colourway not in self.format.colourways:
            self.problem(f"has the celebration colourway '{self._shown(colourway) if colourway is not None else ''}'; a "
                         f"colourway is {', '.join(self.format.colourways)}.")
        glow = value.get("glow")
        if not self._number(glow) or not 0 <= glow <= 1:
            self.problem(f"has a celebration glow of '{self._shown(glow) if glow is not None else ''}'; the glow's "
                         "opacity is a number from 0 to 1.")

    def check_variants(self, root: dict) -> None:
        listed = root.get("variants")
        if not isinstance(listed, list) or not listed:
            self.problem(f"must list its theme variants: one or both of {', '.join(self.format.variants)}.")
            return
        for item in listed:
            if item not in self.format.variants:
                self.problem(f"lists the variant '{item}'; a variant is {', '.join(self.format.variants)}.")
            elif item in self.variants:
                self.problem(f"lists the variant '{item}' twice.")
            else:
                self.variants.append(item)

    def check_styles(self, root: dict, kind: object) -> None:
        styles, defaults = [], []
        for key, found in (("styles", styles), ("defaultFor", defaults)):
            value = root.get(key, [])
            if not isinstance(value, list):
                self.problem(f"has a '{key}' that is not a list.")
                continue
            for item in value:
                if item not in self.format.families:
                    self.problem(f"lists '{item}' in '{key}'; a play style with a scape is one of "
                                 f"{', '.join(self.format.families)}.")
                elif item not in found:
                    found.append(item)
        if kind == "scape" and not styles:
            self.problem("is a scape but lists no play styles that may pick it.")
        elif kind != "scape" and (styles or defaults):
            self.problem(f"is a {kind} look, so it cannot list play styles; only scapes are picked per style.")
        for family in defaults:
            if family not in styles:
                self.problem(f"is the default {family} scape but does not list {family} among its styles.")

    def image_set(self, value: object, what: str, allow_jpeg: bool = False) -> tuple[int, int, int, int] | None:
        """Checks one image entry; returns its header (width, height, bit depth, color type) when all is well. Every
        piece is a PNG, except that a scene painting may be a JPEG."""
        header = None
        paths = {}
        if isinstance(value, str):
            paths = {v: value for v in self.variants}
        elif isinstance(value, dict):
            for extra in value:
                if extra not in self.variants:
                    self.problem(f"has {what} art for '{extra}', which is not one of the look's variants.")
            paths = {v: value.get(v) for v in self.variants}
        else:
            self.problem(f"has no {what}.")
            return None
        ok = True
        for variant, relative in paths.items():
            if not isinstance(relative, str):
                self.problem(f"has no {variant} {what}: a look with a {variant} variant needs every piece in it.")
                ok = False
                continue
            parts = re.split(r"[\\/]", relative)
            if not relative.strip() or Path(relative).is_absolute() or ":" in relative or any(p in ("..", ".") for p in parts):
                self.problem(f"points its {what} at '{relative}'; images are paths inside the look's folder.")
                ok = False
                continue
            path = self.folder / relative
            if not path.is_file():
                self.problem(f"is missing the file '{relative}' for its {what}.")
                ok = False
                continue
            try:
                found = image_header(path, allow_jpeg)
            except ArtError:
                self.problem(f"has '{relative}' as its {what}, which is not a {'PNG or JPEG' if allow_jpeg else 'PNG'} "
                             "image.")
                ok = False
                continue
            if header is not None and found[:2] != header[:2]:
                self.problem(f"has {what} images of different sizes ({header[0]} x {header[1]} and {found[0]} x "
                             f"{found[1]}); every variant of a piece is the same size.")
                ok = False
            header = found
        return header if ok else None

    def pipeline_mode(self, header: tuple[int, int, int, int] | None, what: str, colour: int) -> None:
        if self.pipeline and header is not None and (header[2] != 8 or header[3] != colour):
            self.problem(f"has a {what} that is {header[2]}-bit {PNG_COLOUR_TYPES.get(header[3], header[3])}; the "
                         f"pipeline writes 8-bit {PNG_COLOUR_TYPES[colour]}.")

    @staticmethod
    def master_shape(header: tuple[int, int, int, int]) -> bool:
        return header[1] > 0 and abs(header[0] / header[1] - MASTER_ASPECT) <= MASTER_ASPECT_TOLERANCE

    def check_scene(self, scene: object, kind: object = None) -> None:
        if not isinstance(scene, dict):
            self.problem("has no scene.")
            return
        image = self.image_set(scene.get("image"), "scene image", allow_jpeg=True)
        if image is not None:
            if not self.master_shape(image):
                self.problem(f"has a {image[0]} x {image[1]} scene; a scene master is 3:2.")
            self.pipeline_mode(image, "scene image", 2)
        rooms_listed = scene.get("rooms") if isinstance(scene.get("rooms"), dict) else {}
        if self.complete(kind) and "trophy" not in rooms_listed:
            self.problem(f"is a {kind} look but has no trophy stage (a 'trophy' room scene).")
        if "thumbnail" in scene:
            thumbnail = self.image_set(scene["thumbnail"], "thumbnail", allow_jpeg=True)
            if thumbnail is not None:
                if not self.master_shape(thumbnail):
                    self.problem(f"has a {thumbnail[0]} x {thumbnail[1]} thumbnail; a thumbnail has its scene's 3:2 "
                                 "shape.")
                self.pipeline_mode(thumbnail, "thumbnail", 2)
        elif self.complete(kind):
            self.problem(f"is a {kind} look but has no thumbnail for the scape picker.")
        if "depth" in scene:
            depth = self.image_set(scene["depth"], "depth map")
            self.check_depth_shape(depth, image, "the scene")
            self.pipeline_mode(depth, "depth map", 0)
        rooms = scene.get("rooms", {})
        if not isinstance(rooms, dict):
            self.problem("has scene rooms that are not an object of room names.")
            rooms = {}
        for room, entry in rooms.items():
            if room not in self.format.rooms:
                self.problem(f"has a scene for the room '{room}'; a room is one of {', '.join(self.format.rooms)}.")
                continue
            entry = entry if isinstance(entry, dict) else {}
            room_image = self.image_set(entry.get("image"), f"{room} scene", allow_jpeg=True)
            if room_image is not None:
                if not self.master_shape(room_image) and not widescreen_title(room, *room_image[:2]):
                    shape = "3:2 or 16:9" if room == "title" else "3:2"
                    self.problem(f"has a {room_image[0]} x {room_image[1]} {room} scene; a scene master is {shape}.")
            self.pipeline_mode(room_image, f"{room} scene", 2)
            if "depth" in entry:
                room_depth = self.image_set(entry["depth"], f"{room} depth map")
                self.check_depth_shape(room_depth, room_image, f"the {room} scene")
                self.pipeline_mode(room_depth, f"{room} depth map", 0)
        safe = self.numbers(scene, "safeArea", 4)
        content = self.numbers(scene, "contentArea", 2)
        if safe and (not all(-FRACTION_SLACK <= v <= 1 + FRACTION_SLACK for v in safe) or safe[2] <= 0
                     or safe[3] <= 0 or safe[0] + safe[2] > 1 + FRACTION_SLACK or safe[1] + safe[3] > 1 + FRACTION_SLACK):
            self.problem("has a safe area that does not fit inside the scene.")
        if content and not all(0 < v <= 1 + FRACTION_SLACK for v in content):
            self.problem("has a content area outside the screen; its width and height are fractions of the screen.")
        for key, top in (("parallax", MAX_PARALLAX), ("depthOfField", 1.0), ("vignette", 1.0)):
            value = scene.get(key)
            if not isinstance(value, (int, float)) or isinstance(value, bool):
                self.problem(f"needs '{key}' as a number from 0 to {top}.")
            elif not 0 <= value <= top:
                self.problem(f"has '{key}' {value}; it must be from 0 to {top}.")
        tint = scene.get("tint")
        if tint is not None:
            for variant in self.variants:
                text = tint if isinstance(tint, str) else tint.get(variant) if isinstance(tint, dict) else None
                if not isinstance(text, str):
                    self.problem(f"has no {variant} scene tint.")
                elif not _COLOR.fullmatch(text):
                    self.problem(f"has the scene tint '{text}'; a color is #RRGGBB or #AARRGGBB.")

    def check_depth_shape(self, depth, image, what: str) -> None:
        if depth is None or image is None:
            return
        image_aspect, depth_aspect = image[0] / image[1], depth[0] / depth[1]
        if abs(depth_aspect - image_aspect) > DEPTH_ASPECT_TOLERANCE * image_aspect:
            self.problem(f"has a {depth[0]} x {depth[1]} depth map for {what}, which is {image[0]} x {image[1]}: "
                         "the shapes must match.")

    def numbers(self, owner: dict, key: str, count: int) -> list[float] | None:
        value = owner.get(key)
        if (not isinstance(value, list) or len(value) != count
                or not all(isinstance(v, (int, float)) and not isinstance(v, bool) for v in value)):
            self.problem(f"needs '{key}' as {count} numbers.")
            return None
        return [float(v) for v in value]

    def check_frames(self, frames: object) -> None:
        if not isinstance(frames, dict):
            self.problem("has no frames.")
            return
        for slot, frame in frames.items():
            if slot not in self.format.slots:
                self.problem(f"has a frame '{slot}' that no screen uses; the frames are {', '.join(self.format.slots)}.")
                continue
            self.check_frame(slot, frame)
        for slot in self.format.slots:
            if slot not in frames:
                self.problem(f"is missing the frame '{slot}'.")

    def check_frame(self, slot: str, frame: object) -> None:
        what = f"frame '{slot}'"
        if not isinstance(frame, dict):
            self.problem(f"has a {what} that is not an object.")
            return
        header = self.image_set(frame.get("image"), what)
        scale = frame.get("scale", 1)
        if not isinstance(scale, int) or isinstance(scale, bool) or not 1 <= scale <= MAX_SCALE:
            self.problem(f"has a {what} drawn at {scale}x; frames are drawn at 1x to {MAX_SCALE}x.")
        insets = self.numbers(frame, "insets", 4)
        if insets is not None:
            if any(v < 0 or abs(v - round(v)) > FRACTION_SLACK for v in insets):
                self.problem(f"has {what} insets that are not whole, non-negative pixel counts.")
            elif header is not None and (insets[0] + insets[2] >= header[0] or insets[1] + insets[3] >= header[1]):
                self.problem(f"has {what} insets ({', '.join(f'{v:g}' for v in insets)}) that leave no center in its "
                             f"{header[0]} x {header[1]} image.")
            for key in ("padding", "narrowPadding"):
                if key in frame:
                    self.check_padding(frame, what, insets, key)
        for key in ("edges", "center"):
            if key in frame and frame[key] not in self.format.fills:
                self.problem(f"has a {what} that fills its {key} by '{frame[key]}'; a fill is "
                             f"{', '.join(self.format.fills)}.")
        self.pipeline_mode(header, what, 6)
        states = frame.get("states", {})
        if not isinstance(states, dict):
            self.problem(f"has {what} states that are not an object of state names.")
            states = {}
        for state, value in states.items():
            if state not in self.format.states:
                self.problem(f"has {what} art for the state '{state}'; a state is one of {', '.join(self.format.states)}.")
                continue
            state_header = self.image_set(value, f"{what} {state} art")
            if state_header is not None and header is not None and state_header[:2] != header[:2]:
                self.problem(f"has {what} {state} art of {state_header[0]} x {state_header[1]}; state art must match "
                             f"the frame's {header[0]} x {header[1]}.")
            self.pipeline_mode(state_header, f"{what} {state} art", 6)
        if self.pipeline and header is not None and insets is not None and not self.problems_for(what):
            self.check_frame_art(slot, frame, insets)

    def check_padding(self, frame: dict, what: str, insets: list[float], key: str) -> None:
        """LookReader.Padding: whole, non-negative image pixels, each within its inset."""
        padding = self.numbers(frame, key, 4)
        if padding is None:
            return
        name = "narrow padding" if key == "narrowPadding" else "padding"
        if any(v < 0 or abs(v - round(v)) > FRACTION_SLACK for v in padding):
            self.problem(f"has {what} {name} that is not whole, non-negative pixel counts.")
        elif any(p > i for p, i in zip(padding, insets)):
            self.problem(f"has {what} {name} ({', '.join(f'{v:g}' for v in padding)}) beyond its insets "
                         f"({', '.join(f'{v:g}' for v in insets)}); a rim lies within the corners and edges.")

    def problems_for(self, what: str) -> bool:
        return any(what in p for p in self.problems)

    def check_frame_art(self, slot: str, frame: dict, insets: list[float]) -> None:
        for variant, relative in variant_paths(frame.get("image"), self.variants).items():
            with Image.open(self.folder / relative) as image:
                rgba = rgba_array(image)
            check = check_frame(rgba, tuple(int(v) for v in insets), frame.get("edges", "stretch"),
                                frame.get("center", "stretch"))
            for error in check.errors:
                self.problem(f"has frame '{slot}' {variant} art where {error}.")

    # -- the title (LookReader.Title.cs) ----------------------------------------------------------------------------

    def check_title(self, title: object, kind: object) -> None:
        if kind != "menu":
            self.problem(f"has a title, but it is a {kind} look; only the menu look dresses the title screen.")
            return
        if not isinstance(title, dict):
            self.problem("has a title that is not an object.")
            return
        size = title.get("size")
        if not (isinstance(size, list) and len(size) == 2 and all(isinstance(v, int) and not isinstance(v, bool)
                                                                and v > 0 for v in size)):
            self.problem("needs the title's 'size' as two positive whole numbers: the title scene's width and height "
                         "in pixels.")
        logo = title.get("logo")
        if isinstance(logo, dict):
            self.title_item(logo, "title logo", stands_on_table=False)
            self.title_pin(logo, "title logo")
        else:
            self.problem("has a title without a logo.")
        spots = title.get("spots")
        if not isinstance(spots, list):
            self.problem("needs the title's 'spots' as a list of world spots.")
            spots = []
        worlds: set[str] = set()
        for spot in spots:
            if not isinstance(spot, dict):
                self.problem("has a title spot that is not an object.")
                continue
            world = spot.get("world") if isinstance(spot.get("world"), str) else ""
            what = f"title spot '{world}'"
            if not _ID.fullmatch(world):
                self.problem(f"has a title spot for the world '{world}'; a world id is lower-case letters and digits "
                             "separated by hyphens.")
                continue
            if world in worlds:
                self.problem(f"has two title spots for the world '{world}'.")
                continue
            worlds.add(world)
            self.title_pin(spot, what)
            if spot.get("motion") not in self.format.motions:
                self.problem(f"has a {what} that moves by '{spot.get('motion')}'; a motion is "
                             f"{', '.join(self.format.motions)}.")
            if spot.get("effect") not in self.format.title_effects:
                self.problem(f"has a {what} that plays the effect '{spot.get('effect')}', which does not exist "
                             f"(known: {', '.join(sorted(self.format.title_effects))}).")
            for key, name in (("prop", "prop"), ("standIn", "stand-in")):
                if isinstance(spot.get(key), dict):
                    self.title_item(spot[key], f"{what} {name}", stands_on_table=True)
                else:
                    self.problem(f"has no {what} {name}.")
        creatures = title.get("creatures", [])
        if not isinstance(creatures, list):
            self.problem("has title 'creatures' that are not a list.")
            creatures = []
        names: set[str] = set()
        for creature in creatures:
            name = creature.get("name") if isinstance(creature, dict) and isinstance(creature.get("name"), str) else ""
            what = f"title creature '{name}'"
            if not _ID.fullmatch(name) or name in names:
                self.problem(f"has a title creature named '{name}'; each creature has its own name of lower-case "
                             "letters and digits separated by hyphens.")
                continue
            names.add(name)
            self.title_pin(creature, what)
            self.title_item(creature, what, stands_on_table=True)
            if "letter" in creature:
                self.title_letter(creature["letter"], what)
        self.title_shadow(title.get("shadow"))

    def title_item(self, item: dict, what: str, stands_on_table: bool) -> None:
        header = self.image_set(item.get("image"), what)
        self.pipeline_mode(header, what, 6)
        box = self.numbers(item, "box", 4)
        if box is not None and (box[2] <= 0 or box[3] <= 0):
            self.problem(f"has a {what} box with no area.")
        elif box is not None and header is not None:
            shape = (header[0] / header[1]) / (box[2] / box[3])
            if abs(shape - 1) > TITLE_SHAPE_TOLERANCE:
                self.problem(f"has {what} art of {header[0]} x {header[1]}, which doesn't have its {box[2]:g} x "
                             f"{box[3]:g} box's shape.")
        if stands_on_table:
            self.numbers(item, "base", 2)
            footprint = item.get("footprint")
            if not isinstance(footprint, (int, float)) or isinstance(footprint, bool) or footprint <= 0:
                self.problem(f"needs the {what}'s 'footprint' (the width it stands on, in the title's pixels) as a "
                             "positive number.")
            z = item.get("z")
            if not isinstance(z, int) or isinstance(z, bool):
                self.problem(f"needs the {what}'s 'z' (its draw order) as a whole number.")

    def title_pin(self, owner: dict, what: str) -> None:
        if "pin" not in owner:
            return
        pin = owner["pin"]
        if not isinstance(pin, list):
            self.problem(f"has a {what} pin that is not a list of edges.")
            return
        seen: list[str] = []
        for edge in pin:
            if edge not in TITLE_EDGES:
                self.problem(f"pins its {what} to '{edge}'; an edge is left, top, right or bottom.")
            elif edge in seen:
                self.problem(f"pins its {what} to '{edge}' twice.")
            else:
                seen.append(edge)
        if {"left", "right"} <= set(seen) or {"top", "bottom"} <= set(seen):
            self.problem(f"pins its {what} to two opposite edges; it can follow only one edge on each axis.")

    def title_letter(self, letter: object, what: str) -> None:
        if not isinstance(letter, dict):
            self.problem(f"has a {what} letter that is not an object.")
            return
        text = letter.get("text") if isinstance(letter.get("text"), str) else ""
        if not text.strip() or len(text) > 2:
            self.problem(f"has a {what} letter '{text}'; a tile shows one or two characters.")
        self.numbers(letter, "center", 2)
        size = self.numbers(letter, "size", 2)
        if size is not None and (size[0] <= 0 or size[1] <= 0):
            self.problem(f"has a {what} letter on a tile face with no area.")
        angle = letter.get("angle")
        if not isinstance(angle, (int, float)) or isinstance(angle, bool):
            self.problem(f"needs 'angle' as a number from -{MAX_LETTER_ANGLE:g} to {MAX_LETTER_ANGLE:g}.")
        elif not -MAX_LETTER_ANGLE <= angle <= MAX_LETTER_ANGLE:
            self.problem(f"has 'angle' {angle}; it must be from -{MAX_LETTER_ANGLE:g} to {MAX_LETTER_ANGLE:g}.")

    def title_shadow(self, shadow: object) -> None:
        if not isinstance(shadow, dict):
            self.problem("needs the title's 'shadow' with a contact shadow for each variant.")
            return
        for variant in self.variants:
            own = shadow.get(variant)
            if not isinstance(own, dict):
                self.problem(f"has no {variant} title shadow.")
                continue
            self.numbers(own, "offset", 2)
            size = self.numbers(own, "size", 2)
            if size is not None and (size[0] <= 0 or size[1] <= 0):
                self.problem(f"has a {variant} title shadow with no area.")
            opacity = own.get("opacity")
            if not isinstance(opacity, (int, float)) or isinstance(opacity, bool) or not 0 <= opacity <= 1:
                self.problem("needs 'opacity' as a number from 0 to 1.")

    def check_colors(self, colors: object) -> None:
        if not isinstance(colors, dict):
            self.problem("has no colors.")
            return
        for name in colors:
            if name not in self.format.variants:
                self.problem(f"has colors for '{name}', which is not a theme variant.")
        known = set(self.format.required_tokens) | set(self.format.optional_tokens)
        for variant in self.variants:
            tokens = colors.get(variant)
            if not isinstance(tokens, dict):
                self.problem(f"has a {variant} variant but no {variant} colors.")
                continue
            for token, value in tokens.items():
                if token not in known:
                    self.problem(f"sets the unknown color token '{token}' ({variant}).")
                elif not isinstance(value, str) or not _COLOR.fullmatch(value):
                    self.problem(f"sets the color token '{token}' ({variant}) to '{value}'; a color is #RRGGBB or "
                                 "#AARRGGBB.")
            for token in self.format.required_tokens:
                if token not in tokens:
                    self.problem(f"is missing the color token '{token}' from its {variant} colors.")
            trail = sum(token in tokens for token in self.format.trail_tokens)
            if 0 < trail < len(self.format.trail_tokens):
                self.problem(f"sets only some of the trail colors in its {variant} colors; a look sets all of "
                             f"{', '.join(self.format.trail_tokens)} or none.")


def validate_look(folder: Path, pipeline: bool = True) -> list[str]:
    """Every problem with a look folder, each naming the look and the piece; empty when the look is sound."""
    return LookValidator(folder, pipeline).run()
