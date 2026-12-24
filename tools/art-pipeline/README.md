# Art pipeline

These tools turn generated art into look folders for the look system:
`src/Baffleword.App/Assets/Looks/<look-id>/`. The source paintings they start
from are not in this repository; what they produce is.

- Frames are fitted to their exact 2x size and 9-slice insets.
- Scenes are upscaled to a 3:2 master, then sized for shipping, as PNG or as
  JPEG.
- Depth maps come from Depth Anything V2 Small.
- The menu look's title sprites (logo, world props, stand-ins and creatures)
  are cut from their generations to their layout boxes.
- `build_look.py` assembles the whole folder from a manifest and can prove
  that a shipped folder is exactly what its manifest builds.

The tools and models run on a workstation. None of them ships with the game,
and what they produce is Baffleword's own art.

**AI disclosure.** Art built here is AI-assisted. The pieces are generated
with OpenAI image generation, through ChatGPT or the Codex CLI. The large
scene textures use FidelityFX spatial scaling. Depth Anything V2 Small estimates
depth maps. The
credits in the game disclose this for every piece.

The trail behind each piece:

- Every PNG the pipeline writes carries a `Comment` chunk, and every JPEG a
  comment, that names its source file's SHA-256.
- `build_look.py --report` lists every source, its hash and what was done to
  it.
- Keep the raw downloads, with their C2PA data, as provenance.

| File | Purpose |
|---|---|
| `fit_frame.py` | Fits a raw generated frame to a piece's exact size and insets, or grades a fitted light frame into its dark variant. |
| `build_large_scenes.py` | Builds every shipping scene's large-display JPEG with AMD FidelityFX CLI v1.0.3. |
| `upscale.py` | Earlier experimental Real-ESRGAN workflow. Its weights require a confirmed license. |
| `depth.py` | Makes a depth map with Depth Anything V2 Small on the CPU (onnxruntime). |
| `build_look.py` | Builds a complete look folder from a manifest, `--check`s a folder against its manifest, or starts a manifest from an existing look (`--init-from`). |
| `fetch_tools.py` | Downloads, verifies and installs everything pinned in the lock, and makes the pipeline's Python environment. |
| `tokens.py` | Measures a look's color tokens against every pixel of the frame faces they are drawn on, and suggests colors that pass. |
| `padding.py` | Measures how far each text frame's rim and corner ornaments reach in, against the text colors drawn on it: the padding the game keeps the frame's content inside. |
| `art_common.py` | Shared code: image checks, premultiplied resampling, 9-slice fitting, backgrounds, grades, and the look validator. |
| `grades.json` | Grade presets: `lamplight` and `lamplight-props` for derived dark variants, `plank-even`, `felt-even` and `gloss-even` for a frame's inside. |
| `art-pipeline.lock.json` | Every download, pinned by version, URL, size and SHA-256, with its license and approval. |
| `test_art_pipeline.py` | The tests. |

## Setup

Python 3.14 on Windows x64. Run every script with `python -I`, so nothing from
the current folder or the environment is imported.

```powershell
python -I tools/art-pipeline/fetch_tools.py setup     # once: wheels, depth model, environment
python -I tools/art-pipeline/fetch_tools.py status    # what is pinned, approved and verified
$py = "$env:LOCALAPPDATA\baffleword-tools\venv\Scripts\python.exe"
```

`setup` downloads the approved wheels and the depth model into the cache. It
creates `<cache>\venv` from those wheels only, with pip running offline
(`--no-index --no-deps`), and opens the model in onnxruntime to prove it
decodes. Run the scripts with `$py` so the pinned numpy, Pillow and
onnxruntime are the ones in use. `fit_frame.py`, `build_look.py` and the
tests also run on a plain Python that has numpy and Pillow.

The cache is `%LOCALAPPDATA%\baffleword-tools`, or `$BAFFLEWORD_TOOLS_CACHE`.
`fetch_tools.py` refuses any cache inside the repository or inside a
Downloads folder. A download goes to `downloads\<name-version>\` and is kept
only when all of these hold:

- its size and SHA-256 match the lock;
- its magic bytes are right (a zip, or an ONNX protobuf);
- it opens: zips pass their CRC test, and the model loads in onnxruntime.

Archives are extracted into a new folder of their own under `tools\`. Absolute
paths, `..`, drive letters and links are refused, and the folder must hold
exactly the files pinned in the lock. An entry with `"approved": false` is
never downloaded.

## Workflow

1. **Generate** each piece in ChatGPT on a transparent background (a PNG with
   an alpha channel). Generate a scene with no UI and no text, at 1536 x 1024.
2. **Fit frames** with `fit_frame.py`, or let `build_look.py` do it from the
   manifest.
3. **Build large-display scenes** with `build_large_scenes.py` after placing the base paintings in the look.
4. **Make depth maps** with `depth.py` from the master.
5. **Write a manifest:** `build_look.py --init-from <look> manifest.json`, then
   fill in the sources and pin their SHA-256.
6. **Build:** `build_look.py manifest.json`. This replaces `<Looks>/<id>/`
   only when the result passes every check.
7. **Check:** `build_look.py manifest.json --check`, then run the game's
   tests (`LookCatalogLoaderTests` checks the shipped catalog).

## fit_frame.py

```powershell
& $py -I tools/art-pipeline/fit_frame.py raw.png --piece buttonPrimary --out buttonPrimary-light.png
& $py -I tools/art-pipeline/fit_frame.py raw.png --size 192x96 --insets 28,28,28,28 --out piece.png
& $py -I tools/art-pipeline/fit_frame.py --dark-from buttonPrimary-light.png --out buttonPrimary-dark.png
```

The piece's size, insets and fills come from a look (`--look`, the tabletop
by default): its `look.json` and the size of the piece's current image. A fit
goes through four steps.

1. **Background.** Real transparency is trimmed to the art's alpha box.
   - A faint near-transparent haze around the art counts as background, and
     is cleared.
   - A painted checkerboard is refused, even with `--key`.
   - A flat color is refused unless `--key auto` (or `--key #RRGGBB`) keys it
     out. Keying is matted: the art's own color is spread out from its solid
     inside, each edge pixel's alpha is measured on the line from the key to
     that color, and the color is unmixed from the key, so no halo is left.
     Pick a key color far from the art's edge.
   - An image that is opaque to its edges is refused unless `--opaque`.
   - A body whose alpha sits on one level from 240 to 254 is lifted to
     opaque. ChatGPT writes 253.
2. **Resampling.** LANCZOS on premultiplied alpha in 32-bit float, so edges
   get no dark fringes.
   - The fit is 9-slice aware: the corners are scaled the same across and
     down, so they keep their shape, and only the middle bands take up a
     difference in shape. ChatGPT's 2:1 buttons come out about 3:1, and fit
     cleanly.
   - When the art already has the piece's shape, the result equals one plain
     resize. A fitted frame given back as a source comes out unchanged.
3. **Checks.** A corner or edge region the art doesn't reach is an error.
   Detail along a stretched edge or center that a smooth trend can't follow
   (an ornament, a texture) is a warning, and so is a seam in a tiled one.
   `--strict` makes warnings errors. Nothing is written when there is an
   error.
4. **Output.** An 8-bit RGBA PNG at the piece's size.

`--dark-from` grades a fitted light frame with a preset from `grades.json`.
Alpha is left alone.

## upscale.py

```powershell
& $py -I tools/art-pipeline/upscale.py scene-light.png --master scene-light-master.png --ship scene-light-1536.png
```

The scene must be 3:2 within 1.5%. realesrgan-ncnn-vulkan enlarges it 4x on
the GPU with `realesrgan-x4plus`. The result is resized with LANCZOS to the
master (`--master-size`, 3840 x 2560), and from the master to each shipped
size. Give one `--ship` per file, with `--ship-size` in the same order;
without `--ship-size` the size is 1536 x 1024, the placeholders' size today.

The program has no CPU mode: its `main.cpp` refuses any device that isn't a
Vulkan GPU. Without one, the script says so plainly
(`vulkaninfo --summary` lists a machine's devices). This workstation has
one, an Intel Iris Xe with Vulkan 1.4.

`--report` records the device, the timings and every hash.

## depth.py

```powershell
& $py -I tools/art-pipeline/depth.py scene-light-master.png --out depth-light.png --raw-out depth-light-raw.png
```

1. The scene is prepared as the model's `preprocessor_config.json` says. It
   keeps its shape: the side that changes least goes to 518 px, both sides
   round to multiples of 14 (bicubic), and the ImageNet mean and deviation
   are taken out. A 1536 x 1024 or 3840 x 2560 scene becomes 784 x 518.
2. The model returns relative inverse depth: larger is nearer.
3. The estimate is normalized between its 1st and 99th percentiles, resized
   to `--size` (768 x 512, half the scene), rounded to 8-bit grayscale and
   blurred (`--blur 3`).

Near is white, far is black, and mid-grey stays still. That matches the
game: the drift shader in `src/Baffleword.Fx/Scenes/SceneRenderer.cs` reads
the red channel and moves white with the drift and black against it. It also
matches the placeholder depth maps (8-bit grayscale, 768 x 512, blur 3).

`--raw-out` keeps the normalized map at the model's resolution as an
unblurred 16-bit PNG, so `build_look.py` can make any depth size from it.
The output is the same byte for byte from run to run.

## build_look.py

```powershell
$art = "<the art folder that holds the raw generations>"
& $py -I tools/art-pipeline/build_look.py --init-from src/Baffleword.App/Assets/Looks/tabletop "$art\tabletop.json"
& $py -I tools/art-pipeline/build_look.py "$art\tabletop.json" --report "$art\tabletop-build.json"
& $py -I tools/art-pipeline/build_look.py "$art\tabletop.json" --check
```

The build runs in seven steps. A failure lists every problem at once.

1. Every source is checked: magic bytes, a full decode, and its SHA-256 when
   the manifest pins one. An unpinned source is a warning that prints the
   hash to pin.
2. Frames and state art are fitted as `fit_frame.py` does, and derived
   variants are graded. A frame's `interior` grade evens out the part inside
   its rim (see [Grades](#grades)). State art with `"cropLike": "image"` is
   fitted from its normal art's box instead of its own, so a pressed or focus
   state drawn on the same canvas lines up with the normal art and the swap
   doesn't jump (a glow beyond the button is cut). A canvas a pixel or two off
   the normal art's (2% at most) gets the box scaled to it. A frame marked
   `"seamless": true` (its edges or center tile) has the difference between
   each tiled piece's first and last slice spread linearly along the piece,
   so a texture or ruled lines that drift a little across it repeat without
   a seam; the corners and stretched pieces are untouched.
3. Scenes are resized from their master to `scene.size`, and depth maps to
   `scene.depthSize` (half the scene by default). With `"format": "jpeg"` the
   scenes ship as JPEG: quality 92, baseline, full-resolution color (no
   chroma subsampling), one comment. A world's or scape's trophy stage is the
   room `trophy`, and `scene.thumbnail` (`{"size": [384, 256]}`) resamples the
   built scene into the scape picker's thumbnail (`scene/thumb-<variant>`).
   The particle sheet is cut into its grid's cells (alpha 240 and up made
   opaque, below 16 cleared), and each cell is resampled on its own to
   `particles.cell` pixels (128 by default), so no sprite bleeds into the next
   cell; an empty cell is refused.
4. Each title sprite is cut from its generation: alpha 240 and up is made
   opaque and alpha below 16 cleared, the art is cropped to its alpha-16 box,
   and it is resampled to its layout box times the ship scale (`shipScale`,
   1.5 by default; the logo ships at 2). The cut box must match the box the
   layout was measured on (`bbox`, within 2 px), so the wrong generation can't
   slip in. A dark sprite is either cut from its own generation, optionally
   with its light art's box (`cropLike`, for a dark painting whose glow
   reaches further), or graded from the light sprite (`keepGlow` leaves lava,
   flames and sparks as they are). The footprint each sprite stands on is
   measured from its lowest solid rows.
5. `look.json` is written in format 1 with `"placeholder": false`, in the
   game's slot order, with the look's `particles` (or its `ambient` preset),
   `season`, `celebration` and thumbnail. A frame whose manifest entry has
   `"padding"` gets it: four image-pixel counts as given (with an optional
   `narrowPadding` beside them), or `"measured"` (`padding.py`) on the built
   normal art of every variant against that variant's text colors, which
   writes both, for the frames text is drawn on (`card`, `listPanel`,
   `panel`, `plaque` and the three buttons). The game keeps a framed
   control's content at least that far in, so its text never sits on the rim
   or a corner ornament; a frame drawn narrow uses `narrowPadding`.
6. The folder is validated, and only then is `<out>/<id>` replaced: stale
   files go, and every built file is written. The validation is a Python
   port of the game's checks in `LookReader.cs`, `LookReader.Particles.cs`
   and `LookReader.Title.cs`, plus the pipeline's own: 8-bit RGBA frames,
   sprites and particle sheets, RGB scenes, grayscale depth maps, and no
   empty frame corner or edge.
7. The color tokens are measured on the built faces (`tokens.py`); a token
   below 4.5:1 on a face it is drawn on is a warning, which `--strict`
   refuses.

The names it checks against (slots, rooms, states, variants, kinds, fills,
play styles, seasons, color tokens and the trail's four, ambient presets,
particle motions, celebration colourways, title motions and title effects)
are read from the game's C# sources, so they can't drift.

PNGs are written at zlib level 9 with Pillow's optimizer, which gives the same
bytes every time. On the production tabletop that is 0.5% smaller than level 9
alone (14,093,711 to 14,026,498 bytes over 100 PNGs). oxipng 10.2.1
(`-o max --nx`, MIT) would save 3.8% more and Zopfli 4.1%, so a stronger
optimizer was not worth another pinned tool: what is left is the art itself.

`--check` builds into a temporary folder and compares every file byte for
byte with `<out>/<id>`. It lists changed, missing and extra files, and any
look problem.

`--out` defaults to the game's Looks folder. Reports must go elsewhere: every
JSON and PNG under that folder ships, so the scripts refuse a report path
there.

### The manifest

`--init-from` writes a manifest from an existing look, with every source
left empty (a frame's padding is copied as numbers). A trimmed example:

```json
{
  "schema": 1,
  "look": {"id": "tabletop", "name": "Game-night tabletop", "kind": "menu", "styles": [], "defaultFor": [],
           "variants": ["light", "dark"], "ambient": "ambient.dust-motes"},
  "sources": ".",
  "scene": {
    "size": [1536, 1024], "depthSize": [768, 512],
    "image": {"light": {"source": "masters/tabletop-light.png", "sha256": "…"},
              "dark": {"source": "masters/tabletop-dark.png", "sha256": "…"}},
    "depth": {"light": {"source": "depth/tabletop-light-raw.png", "sha256": "…", "blur": 3},
              "dark": {"from": "light"}},
    "safeArea": [0.0625, 0.0859, 0.875, 0.8281], "contentArea": [0.74, 0.86],
    "parallax": 0.006, "depthOfField": 0.65, "vignette": 0.35,
    "tint": {"light": "#1FFFF4DC", "dark": "#2E0C0603"}
  },
  "frames": {
    "buttonPrimary": {
      "size": [192, 96], "insets": [28, 28, 28, 28], "scale": 2,
      "image": {"light": {"source": "raw/buttonPrimary-light-g1.png", "sha256": "…"},
                "dark": {"from": "light", "grade": "lamplight"}},
      "states": {"pressed": {"light": {"source": "raw/buttonPrimary-pressed.png"},
                             "dark": {"from": "light", "grade": "lamplight"}}}
    }
  },
  "colors": {"light": {"TextStrong": "#2B1A0C"}, "dark": {"TextStrong": "#2B1A0C"}}
}
```

Every frame slot must be present, `colors` needs every required token per
variant, and `scene.rooms` takes optional room scenes (a room without a
`depth` stays still). `scene.format` is `png` (the default) or `jpeg`. Source
paths are relative to `sources`, which is itself relative to the manifest.
Each variant entry is one of:

| Entry | Settings |
|---|---|
| `{"source": …}` for a frame or state | `sha256`, `grade`, `key` (`auto` or `#RRGGBB`), `opaque`, `alphaFloor` (0 to 254), `interior` (`{"grade": …, "inset": <rim width in px>}`); a state also `cropLike` (`"image"`: fit with its normal art's box) |
| `{"source": …}` for a particle sheet | `sha256` |
| `{"source": …}` for a scene | `sha256`, `grade` |
| `{"source": …}` for a depth map | `sha256`, `blur` (8- or 16-bit grayscale PNG, near is white) |
| `{"source": …}` for a title sprite | `sha256`, `cropLike` (another variant whose box to cut with) |
| `{"from": "<variant>"}` | `grade` for frames, scenes and title sprites, and `keepGlow` for a title sprite. A depth map reuses the other variant's map. |

A world or a scape replaces `look.ambient` with its own `particles`:
`{"image": {<variant>: {"source": …}}, "columns": 4, "rows": 2, "cell": 128,
"emitters": [...]}`, where each emitter names its `frames` (counted from 1; a
pair `[5, 6]` alternates, a flap or a tumble), its `motion` (`fall`, `rise`,
`drift`, `flutter`, `twinkle`, `rain` or `shoot`), its `rate` (particles a
second per megapixel, at most 40), its `size` (two shares of the region's
shorter edge, at most 0.2), and optionally a `region` and an `angle`. It also
has the `trophy` room, `scene.thumbnail` and the `celebration`
(`{"colourway": "crimson" | "gold", "glow": 0 to 1}`), which go into
`look.json` as they are; a seasonal scape names its `look.season`
(`carnival` or `marigoldNight`).
The menu look's `title` holds the title scene's `size`, the `shipScale`, the
contact `shadow` per variant, the `logo`, the `spots` and the `creatures`.
Each spot names its `world`, the edges it is `pin`ned to, its hint's
`motion` and `effect`, and its `prop` and `standIn`. Each sprite has its
`image` entries, its layout `box` and the `bbox` of its generation; a sprite
on the table also has its `base` point and its draw order `z`, a creature its
`name`, and a creature holding a tile its live `letter`.

`--init-from` sets these defaults:

- Each frame's dark variant derives from light by `lamplight`.
- Each scene variant has its own source, because each is painted separately.
- The dark depth map reuses the light one, as the placeholders do.
- Each title sprite's dark variant derives from light by `lamplight`, with
  its source and `bbox` left for the art's layout to fill in.

## Grades

`grades.json` holds the presets. Each works in linear light on straight
color, with alpha untouched:

1. `exposure` scales everything by 2^exposure.
2. Highlights, by the original luminance from `highlightStart` up, are
   multiplied toward `highlightGain` (R, G, B).
3. Shadows below `shadowEnd` are pulled down by up to `shadowDepth`.
4. `saturation` scales color around its luminance.
5. A `ceiling`, when set, keeps only `ceilingSlope` of the luminance above it,
   with the hue unchanged.

`lamplight` was fitted to the light and dark frames of the three placeholder
looks, the approved dark theme. Over 1,492,116 solid pixels its mean error
is 0.021 per channel, against 0.072 for the light art unchanged. It is
subtle by design. Dark scenes are painted separately.

`lamplight-props` is the title sprites' evening light: fitted to the four
generated sprite darks (logo, spellbook, TV, jade idol), it takes about a
third off their luminance, as the generated darks do.

`plank-even` and `felt-even` only lower the brightest pixels (a ceiling), so
live text reads on every pixel of the tabletop plaque's plank and the
secondary button's felt. They are used as an `interior` grade: only the part
at least `inset` pixels inside the frame's outline and inside the picture's
edges is graded, with a 2 px feather, so the rim keeps its art. `gloss-even`
does the same for the world and scape faces whose light text would miss
4.5:1 on a gloss streak or a bright fleck (danger buttons, a few panels and
list panels): luminance above 0.11 keeps 15% of its excess.

## tokens.py

```powershell
& $py -I tools/art-pipeline/tokens.py src/Baffleword.App/Assets/Looks/verdant-meadow --suggest
```

Each text token is measured against every opaque pixel of the 9-slice center
of the faces the app draws it on (the card and the list panel carry the card
text, the panel and the plaque the felt text, each button its own label, the
tiles their letters), in every variant. A token passes on a face when 98% of
those pixels reach 4.5:1, the rule the game's readability gates apply to the
pixels behind each text. The letters must also reach 4.5:1 on their halos,
the heading's fills on its outline, and the card text on the surfaces a look
sets under it (`Surface`, `SurfaceMuted` and `AccentFaint`: the Arcade's slot
counts and key caps, and the Cipher key). `--suggest` mixes each failing token
toward black or white by the smallest step that passes on all its faces, with
a little margin; `--all` prints every reading.

## padding.py

```powershell
& $py -I tools/art-pipeline/padding.py src/Baffleword.App/Assets/Looks/verdant-meadow
```

Prints the padding and the narrow padding each text frame of a built look
needs, beside the ones it ships with. A pixel is in the way when a text
color drawn on the frame falls below 4.5:1 on it, or the art isn't opaque
there. On each side:

1. The rim's depth. The face starts at the first 4 px on screen with nothing
   in the way; beyond that, a line along the side that is mostly in the way is
   the rim's too (an inner gold line), unless the face has lines like it
   (ruled paper), whose lines are the face's. The depth is the 98th
   percentile along the side, so a stray glint can't decide it.
2. Raised where a corner's ornament reaches past both rims. The padding
   clears it across the frame, beside the content, unless clearing it
   downwards takes less than half the step, since most of the game's frames
   have more room across than down. The narrow padding, for a frame drawn
   narrow (a rail beside the board), clears it downwards unless clearing it
   across takes less than half the step, so the content keeps its width.
3. Plus 2 px on screen for the ring the readability gates read around each
   letter, and never more than the inset.

The normal art of every variant is measured and the largest padding kept. In
the game, `NineSliceFrame` lays its content out with the larger of its own
padding and the skin's, side by side (the narrow one where the frame
`IsNarrow`).

## build_sprites.py

```powershell
& $py -I tools/art-pipeline/build_sprites.py <manifest.json> --art <folder of source art>
& $py -I tools/art-pipeline/build_sprites.py <manifest.json> --art <folder of source art> --check
```

Builds the Arcade's sprite sheets into `src/Baffleword.App/Assets/Sprites`
from a manifest that names each sheet's folder in the art library, pins its
PNG and JSON by SHA-256 and says the pack it loads with (`null`: always
loaded). For each sheet it:

1. checks both files against their pins, the PNG's magic bytes, full decode
   and RGBA mode, and that the image is exactly its frame grid;
2. trims every frame to its visible pixels plus a 2 px transparent margin,
   recording where that box sits in the frame (an empty frame keeps nothing);
3. packs the boxes into pages of at most 4096 px a side, with a 4 px gutter
   around each so filtered drawing never bleeds, and clears the color under
   fully transparent pixels;
4. writes each page as high-quality WebP with an exact alpha channel, carrying its source's SHA-256 in XMP,
   and the sheet's JSON with `image` replaced by `atlas` (the pages and, per
   frame, `[page, x, y, width, height, x in frame, y in frame]`),
   `source_sha256` and `pack`.

A changed source, a grid that doesn't divide the image, a frame too large for
a page or a file over 50 MB is refused with the sheet named. `--check` builds
into a temporary folder and compares every shipped file byte for byte, so a
shipped sheet is known to come from its manifest. The game draws each frame
back where its grid drew it (`SpriteSheet` in Baffleword.Fx), decodes the
pages on Linux, Windows and macOS (`WebPDecodeTests`, and the sprite-decode
workflow on macOS), and loads a sheet with a pack only while a level needs it.

## Tests

```powershell
python -I tools/art-pipeline/test_art_pipeline.py      # or: python -m pytest tools/art-pipeline
```

98 tests, using synthetic images and the shipped looks only, with no
download, model or GPU. They cover:

- the fit maths: corner scale, middle squeeze, corners that stay round, and
  a fit that equals a plain resize;
- background detection: checkerboards of several sizes and grays refused,
  and stripes, gradients and noise not taken for one; flat colors and
  matted keying; near-transparent haze; art touching the border; the 253
  plateau;
- premultiplied resizing with no dark fringe, and a negative control that
  catches a straight-alpha resize;
- the 9-slice checks: empty corners, ornaments, smooth shading, texture and
  tile seams;
- the lamplight grade, the luminance ceiling, the interior grade that leaves
  the rim alone, depth normalization, and the upscaler's device detection and
  post-processing;
- download verification and safe extraction;
- the token check on every shipped world and scape, on a failing token and on
  the chip and key surfaces, and its suggestions;
- the padding measurement: a rim, an inner line beyond the face's start, a
  corner ornament cleared across (or down, when that is under half the step)
  and, drawn narrow, the other way round, a speck on the face, ruled lines
  that are the face's, art the scene shows through, the largest padding of
  the variants, and every shipped world and scape shipping both paddings it
  measures;
- the look validator on the shipped looks, on a broken one, on a broken title
  (a repeated world, opposite pins, an unknown motion or effect, a bad letter,
  art of the wrong shape, a missing sprite) and on a title in a scape;
- a whole look built from a manifest: the 16 frames as raw generations, one
  keyed from white and one with a 253 body, a room scene, JPEG scenes, and
  the tabletop's title from generated sprites. The frames fit back to their
  art within 0.01 mean per channel; each sprite comes out at its box times
  its ship scale; a dark sprite graded with `keepGlow` keeps its lava, and
  one cut `cropLike` ignores its own halo; a generation whose box doesn't
  match the layout is refused; and `--check` round trips name a changed, a
  missing and an extra file;
- a world look built from a manifest: state art fitted with its normal art's
  box, the particle sheet rebuilt cell by cell without bleeding, the trophy
  stage and the thumbnail, a frame's padding measured from the built art or
  given, a sheet with an empty frame refused, and `--check` passing;
- sprite sheets built from a manifest: every frame drawn back exactly from its
  trimmed box and offset (an empty frame keeping nothing), each page naming
  its source in its XMP, `--check` passing and naming a changed page, and a
  changed pin, a grid that doesn't divide the image, a frame too large for a
  page and a broken manifest each refused with the sheet named.

## Licenses

Checked 2026-10-21. Each tool and model has to allow commercial use of its
output.

| Component | Version | License | Links | Status |
|---|---|---|---|---|
| onnxruntime | 1.31.0 | MIT | [LICENSE at v1.31.0](https://github.com/microsoft/onnxruntime/blob/v1.31.0/LICENSE), [PyPI](https://pypi.org/project/onnxruntime/1.31.0/) | Approved |
| numpy | 2.4.2 | BSD-3-Clause (bundled parts: 0BSD, MIT, Zlib, CC0-1.0) | [LICENSE.txt at v2.4.2](https://github.com/numpy/numpy/blob/v2.4.2/LICENSE.txt), [PyPI](https://pypi.org/project/numpy/2.4.2/) | Approved |
| Pillow | 12.1.1 | MIT-CMU | [LICENSE at 12.1.1](https://github.com/python-pillow/Pillow/blob/12.1.1/LICENSE), [PyPI](https://pypi.org/project/pillow/12.1.1/) | Approved |
| Depth Anything V2 **Small** (ONNX export) | `onnx-community/depth-anything-v2-small` revision `4472b7362082ad9968fee890ca0f1e5aca36b93d`, `onnx/model.onnx` | Apache-2.0 | [Upstream licence statement](https://github.com/DepthAnything/Depth-Anything-V2#license), [upstream model card](https://huggingface.co/depth-anything/Depth-Anything-V2-Small), [ONNX model card](https://huggingface.co/onnx-community/depth-anything-v2-small/blob/4472b7362082ad9968fee890ca0f1e5aca36b93d/README.md) | Approved |
| Real-ESRGAN-ncnn-vulkan (the program) | portable build 20220424 | MIT | [LICENSE](https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/blob/master/LICENSE) | **Blocked by the weights below** |
| Real-ESRGAN (the code) | v0.2.5.0 | BSD-3-Clause | [LICENSE](https://github.com/xinntao/Real-ESRGAN/blob/master/LICENSE) | Not downloaded |
| Real-ESRGAN weights (`realesrgan-x4plus` and the rest) | v0.2.5.0 bundle | **None stated** | [Release v0.2.5.0](https://github.com/xinntao/Real-ESRGAN/releases/tag/v0.2.5.0), [issue 677](https://github.com/xinntao/Real-ESRGAN/issues/677), [issue 1015](https://github.com/xinntao/Real-ESRGAN/issues/1015) | **Blocked: owner decision** |

- **Depth Anything V2.** Only the Small model is Apache-2.0. The upstream
  README says: "Depth-Anything-V2-Small model is under the Apache-2.0 license.
  Depth-Anything-V2-Base/Large/Giant models are under the CC-BY-NC-4.0
  license."
  - The pipeline pins one file, the Small model's fp32 ONNX export. Base,
    Large and Giant are never downloaded, not even to try them.
  - All copies of Small are tagged `apache-2.0`: both ONNX exports
    (`onnx-community/depth-anything-v2-small` and its newer `-ONNX`
    repository) and the transformers port
    (`depth-anything/Depth-Anything-V2-Small-hf`).
- **onnxruntime** is installed without its declared dependencies (flatbuffers,
  packaging, protobuf). Running a model needs only numpy, and fewer packages
  means fewer licenses to track. `pip check` lists the three as missing; that
  is expected.
- **Real-ESRGAN-ncnn-vulkan.** The program's LICENSE file holds two MIT
  licenses, Xintao Wang's (2021) and nihui's realsr-ncnn-vulkan (2019). That
  is why GitHub labels it "NOASSERTION". Its two submodules, built into the
  program, are Tencent's [ncnn](https://github.com/Tencent/ncnn/blob/master/LICENSE.txt)
  and [libwebp](https://github.com/webmproject/libwebp/blob/main/COPYING),
  both BSD-3-Clause.

## Pinned downloads

From `art-pipeline.lock.json`.

- **Wheels.** The SHA-256 values are PyPI's published digests.
- **Model.** The value is the Hugging Face file's LFS object id at the pinned
  revision.

Each value was matched again on download.

| Entry | Version | File | Bytes | SHA-256 |
|---|---|---|---|---|
| numpy | 2.4.2 | `numpy-2.4.2-cp314-cp314-win_amd64.whl` | 12,443,072 | `068cdb2d0d644cdb45670810894f6a0600797a69c05f1ac478e8d31670b8ee75` |
| pillow | 12.1.1 | `pillow-12.1.1-cp314-cp314-win_amd64.whl` | 7,176,748 | `50480dcd74fa63b8e78235957d302d98d98d82ccbfac4c7e12108ba9ecbdba15` |
| onnxruntime | 1.31.0 | `onnxruntime-1.31.0-cp314-cp314-win_amd64.whl` | 15,268,709 | `83e3dbcf6abc6189c4bdf7d329c07ba1133c88172134c266d84b4409aa3b9dbf` |
| depth-anything-v2-small | revision `4472b736…` | `model.onnx` (fp32) | 99,060,839 | `afb6a5c28f3b6bf1618c6e43f02073ef9dfdc70e937502d51603e57b0a1df10c` |
| realesrgan-ncnn-vulkan | 20220424 (Real-ESRGAN v0.2.5.0) | `realesrgan-ncnn-vulkan-20220424-windows.zip` | 45,474,481 | not pinned: blocked, never downloaded |

## Owner decision: upscaler weights

The shipping high-resolution backgrounds use the MIT-licensed AMD FidelityFX CLI.
Run `python tools/art-pipeline/build_large_scenes.py PATH/TO/FidelityFX_CLI.exe`
with the official v1.0.3 Windows executable. The script checks its SHA-256,
reads the live look manifests and rebuilds the corresponding `scene/large`
JPEG files. This method uses the existing painting and requires no model weights.
The notes below document the earlier Real-ESRGAN investigation.
[Official release](https://github.com/GPUOpen-Effects/FidelityFX-CLI/releases/tag/v1.0.3)

**Nothing from Real-ESRGAN has been downloaded.** The plan asks to confirm
the weights' license before the first use, and it can't be confirmed:

- The weights are files attached to the Real-ESRGAN releases. The repository
  is BSD-3-Clause, but no file, page or model card states a license for the
  weights. `weights/README.md` only says "Put the downloaded weights to this
  folder."
- People have asked the rights holder to confirm commercial use since August
  2023 ([677](https://github.com/xinntao/Real-ESRGAN/issues/677),
  [1004](https://github.com/xinntao/Real-ESRGAN/issues/1004),
  [1015](https://github.com/xinntao/Real-ESRGAN/issues/1015),
  [1016](https://github.com/xinntao/Real-ESRGAN/issues/1016)). None has a reply
  from a maintainer.
- The models were trained on DF2K (DIV2K and Flickr2K) and OST. The DIV2K
  page says its data is "made available for academic research purpose only".

`upscale.py` is written for `realesrgan-ncnn-vulkan`, and its lock entry is
marked `"approved": false`. `fetch_tools.py` refuses to download it, and
`upscale.py` stops with this explanation. The choices:

1. **Accept the BSD-3-Clause reading.** Treat the weights as covered by the
   repository's license, as most users of Real-ESRGAN do. It's the best
   quality for painted scenes (`realesrgan-x4plus`), and nothing ships. The
   risk is the missing written statement and the academic-only training data.
2. **Use an upscaler whose weights carry a written license.** For example,
   waifu2x's models live inside its MIT repository
   ([nagadomi/waifu2x](https://github.com/nagadomi/waifu2x)), and
   [waifu2x-ncnn-vulkan](https://github.com/nihui/waifu2x-ncnn-vulkan) (MIT)
   is a portable Windows build of the same kind, release `20250915`,
   SHA-256 `7425be94…adfbdc87`. It suits illustrations, upscales 2x per pass,
   and adds less detail than Real-ESRGAN. `upscale.py` would need a small
   change.
3. **Defer upscaling.** The shipped scene size is 1536 x 1024 today, which is
   ChatGPT's own output, so nothing needs a 3840 x 2560 master until the 4K
   work in M-UI-4. `build_look.py` takes the 1536 x 1024 image as the scene
   source.

To approve option 1, set `"approved": true` on the `realesrgan-ncnn-vulkan`
entry, run `python -I tools/art-pipeline/fetch_tools.py pin
realesrgan-ncnn-vulkan`, check the printed hashes, and copy them into the
lock (`sha256` and `files`).
