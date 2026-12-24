// <copyright file="ParticleAtlas.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One texture holding every particle sprite, so each blend group draws in one call. The procedural sprites are white
/// and tinted per particle through vertex colors; generation is deterministic. An atlas made for a scene with a
/// particle sheet also holds the sheet's frames, below the procedural sprites, drawn in their own colors.
/// </summary>
internal sealed class ParticleAtlas : IDisposable
{
    private const int AtlasWidth = 1024;
    private const int SpritesHeight = 256;
    private const int Padding = 2;

    // Sheet frames are drawn small from large cells, so they keep a wider gap: the lower mip levels never blend
    // neighboring frames.
    private const int SheetPadding = 8;

    private readonly SKImage _raster;
    private readonly SpriteRegion[] _regions;
    private readonly SpriteRegion[] _sheetRegions;
    private SKImage? _texture;
    private GRRecordingContext? _textureContext;

    private ParticleAtlas(SKImage raster, SpriteRegion[] regions, SpriteRegion[] sheetRegions)
    {
        _raster = raster;
        _regions = regions;
        _sheetRegions = sheetRegions;
    }

    /// <summary>Gets the image to sample: the GPU texture when prepared for a GPU context, else the raster.</summary>
    public SKImage Image => _texture ?? _raster;

    /// <summary>Gets the number of sheet frames the atlas holds; 0 without a sheet.</summary>
    public int SheetFrameCount => _sheetRegions.Length;

    /// <summary>
    /// Gets the region of a sprite.
    /// </summary>
    /// <param name="sprite">The sprite.</param>
    /// <returns>The atlas region.</returns>
    public SpriteRegion this[ParticleSprite sprite] => _regions[(int)sprite];

    /// <summary>
    /// Generates the atlas.
    /// </summary>
    /// <param name="sheet">A scene's particle sheet whose frames the atlas also holds, or <see langword="null"/>.</param>
    /// <returns>The atlas.</returns>
    public static ParticleAtlas Create(FxParticleSheet? sheet = null)
    {
        int width = AtlasWidth;
        int height = SpritesHeight;
        if (sheet is not null)
        {
            width = Math.Max(width, sheet.Columns * (sheet.FrameWidth + SheetPadding));
            height += Padding + (sheet.Rows * (sheet.FrameHeight + SheetPadding));
        }

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKSurface surface = SKSurface.Create(info);
        surface.Canvas.Clear(SKColors.Transparent);
        var packer = new Packer(surface.Canvas, width);
        packer.Place(ParticleSprite.Glow, 128, 128, DrawGlow);
        packer.Place(ParticleSprite.Ring, 128, 128, DrawRing);
        packer.Place(ParticleSprite.Star, 128, 128, DrawStar);
        packer.Place(ParticleSprite.Twinkle, 96, 96, DrawTwinkle);
        packer.Place(ParticleSprite.Dot, 64, 64, DrawDot);
        packer.Place(ParticleSprite.Streak, 128, 32, DrawStreak);
        packer.Place(ParticleSprite.Confetti, 64, 32, DrawConfetti);
        SpriteRegion[] sheetRegions = sheet is null ? [] : PlaceSheet(surface.Canvas, sheet);
        return new ParticleAtlas(surface.Snapshot(), packer.Regions, sheetRegions);
    }

    /// <summary>
    /// Gets the region of a sheet frame.
    /// </summary>
    /// <param name="frame">The frame, counted from 0; clamped to the frames the atlas holds.</param>
    /// <returns>The atlas region.</returns>
    public SpriteRegion Sheet(int frame) => _sheetRegions[Math.Clamp(frame, 0, _sheetRegions.Length - 1)];

    /// <summary>
    /// Uploads the atlas once to the GPU context of the host canvas (with mipmaps) so sampling never re-uploads.
    /// Switching contexts drops the old texture; a raster host keeps using the raster image.
    /// </summary>
    /// <param name="gpu">The GPU context, or <see langword="null"/> for raster.</param>
    public void PrepareFor(GRRecordingContext? gpu)
    {
        if (ReferenceEquals(gpu, _textureContext))
        {
            return;
        }

        _texture?.Dispose();
        _texture = null;
        _textureContext = gpu;
        if (gpu is GRContext context)
        {
            _texture = _raster.ToTextureImage(context, true);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _texture?.Dispose();
        _raster.Dispose();
    }

    private static void DrawRadial(SKCanvas canvas, int width, int height, SKColor[] colors, float[] positions)
    {
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(width / 2f, height / 2f),
            Math.Min(width, height) / 2f,
            colors,
            positions,
            SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    private static SKColor White(float alpha) => FxColors.WithOpacity(SKColors.White, alpha);

    // Copies each sheet frame below the procedural sprites, each in a cell of its own with a clear gap around it.
    private static SpriteRegion[] PlaceSheet(SKCanvas canvas, FxParticleSheet sheet)
    {
        var regions = new SpriteRegion[sheet.FrameCount];
        int top = SpritesHeight + Padding;
        using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
        for (int frame = 0; frame < sheet.FrameCount; frame++)
        {
            SKRectI source = sheet.FrameRect(frame);
            (int row, int column) = Math.DivRem(frame, sheet.Columns);
            float x = (float)column * (sheet.FrameWidth + SheetPadding);
            float y = top + ((float)row * (sheet.FrameHeight + SheetPadding));
            var target = SKRect.Create(x, y, sheet.FrameWidth, sheet.FrameHeight);
            canvas.DrawImage(sheet.Image, source, target, new SKSamplingOptions(SKFilterMode.Nearest), paint);
            regions[frame] = new SpriteRegion(
                new SKRect(target.Left + 0.5f, target.Top + 0.5f, target.Right - 0.5f, target.Bottom - 0.5f),
                sheet.FrameWidth / (float)sheet.FrameHeight);
        }

        return regions;
    }

    private static void DrawGlow(SKCanvas canvas, int width, int height) => DrawRadial(
        canvas,
        width,
        height,
        [White(1f), White(0.55f), White(0.18f), White(0.05f), White(0f)],
        [0f, 0.18f, 0.45f, 0.75f, 1f]);

    private static void DrawDot(SKCanvas canvas, int width, int height) => DrawRadial(
        canvas,
        width,
        height,
        [White(1f), White(1f), White(0.6f), White(0f)],
        [0f, 0.45f, 0.7f, 1f]);

    private static void DrawRing(SKCanvas canvas, int width, int height)
    {
        float half = width / 2f;
        float r = half - 8f;
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(half, height / 2f),
            half,
            [SKColors.Transparent, SKColors.Transparent, White(0.4f), SKColors.White, White(0.3f), SKColors.Transparent],
            [0f, (r - 14f) / half, (r - 5f) / half, r / half, (r + 3f) / half, 1f],
            SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    private static void DrawStar(SKCanvas canvas, int width, int height)
    {
        DrawRadial(canvas, width, height, [White(0.9f), White(0.35f), White(0.08f), White(0f)], [0f, 0.12f, 0.35f, 0.6f]);
        float cx = width / 2f;
        float cy = height / 2f;
        using var path = new SKPath();
        for (int arm = 0; arm < 4; arm++)
        {
            float length = arm % 2 == 0 ? width * 0.48f : width * 0.34f;
            AddArm(path, cx, cy, arm * MathF.PI / 2f, length, 3.5f);
        }

        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 1.2f);
        using var arms = new SKPaint { IsAntialias = true, Color = SKColors.White, MaskFilter = blur };
        canvas.DrawPath(path, arms);
        using var core = new SKPaint { IsAntialias = true, Color = SKColors.White };
        canvas.DrawCircle(cx, cy, 4.5f, core);
    }

    private static void DrawTwinkle(SKCanvas canvas, int width, int height)
    {
        DrawRadial(canvas, width, height, [White(0.8f), White(0.2f), White(0f)], [0f, 0.1f, 0.3f]);
        float cx = width / 2f;
        float cy = height / 2f;
        using var path = new SKPath();
        for (int arm = 0; arm < 4; arm++)
        {
            AddArm(path, cx, cy, arm * MathF.PI / 2f, width * 0.49f, 2f);
        }

        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 0.8f);
        using var arms = new SKPaint { IsAntialias = true, Color = SKColors.White, MaskFilter = blur };
        canvas.DrawPath(path, arms);
    }

    private static void AddArm(SKPath path, float cx, float cy, float angle, float length, float halfWidth)
    {
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        path.MoveTo(cx - (sin * halfWidth), cy + (cos * halfWidth));
        path.LineTo(cx + (cos * length), cy + (sin * length));
        path.LineTo(cx + (sin * halfWidth), cy - (cos * halfWidth));
        path.Close();
    }

    private static void DrawStreak(SKCanvas canvas, int width, int height)
    {
        // Elliptical gradient: bright head, long soft tail.
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(width * 0.62f, height / 2f),
            width * 0.5f,
            [SKColors.White, White(0.85f), White(0.25f), SKColors.Transparent],
            [0f, 0.12f, 0.45f, 1f],
            SKShaderTileMode.Clamp,
            SKMatrix.CreateScale(1f, height / (float)width * 1.6f, width * 0.62f, height / 2f));
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    private static void DrawConfetti(SKCanvas canvas, int width, int height)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White };
        canvas.DrawRoundRect(new SKRect(3, 3, width - 3, height - 3), 3, 3, paint);
    }

    private sealed class Packer(SKCanvas canvas, int atlasWidth)
    {
        private int _x;
        private int _y;
        private int _rowHeight;

        public SpriteRegion[] Regions { get; } = new SpriteRegion[Enum.GetValues<ParticleSprite>().Length];

        public void Place(ParticleSprite sprite, int width, int height, Action<SKCanvas, int, int> draw)
        {
            if (_x + width + Padding > atlasWidth)
            {
                _x = 0;
                _y += _rowHeight + Padding;
                _rowHeight = 0;
            }

            int save = canvas.Save();
            canvas.Translate(_x, _y);
            canvas.ClipRect(new SKRect(0, 0, width, height));
            draw(canvas, width, height);
            canvas.RestoreToCount(save);

            // Inset UVs by half a texel so bilinear sampling never bleeds into neighbors.
            var source = new SKRect(_x + 0.5f, _y + 0.5f, _x + width - 0.5f, _y + height - 0.5f);
            Regions[(int)sprite] = new SpriteRegion(source, width / (float)height);
            _x += width + Padding;
            _rowHeight = Math.Max(_rowHeight, height);
        }
    }
}
