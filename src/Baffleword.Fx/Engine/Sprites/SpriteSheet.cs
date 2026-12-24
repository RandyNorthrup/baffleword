// <copyright file="SpriteSheet.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// A sprite sheet with its manifest: one grid image whose frames are equal cells, or a trimmed sheet whose frames are
/// boxes on one or more pages (<see cref="SpriteAtlas"/>), each box drawn at its offset in the frame so it lands exactly
/// where its grid cell would. A frame is drawn so the manifest's tile rectangle lands on the on-screen tile (or, without
/// one, so its pivot or anchor lands on a target point), scaled from the art's tile size to the on-screen tile size. A
/// crossfade (<see cref="SpriteFrame"/>) draws two frames.
/// </summary>
/// <remarks>
/// The images are decoded once, as the sheet loads, so drawing never decodes and <see cref="DecodedBytes"/> is what the
/// sheet holds. The render thread draws a sheet while its owner (the <see cref="SpriteLibrary"/>) may dispose it on the UI
/// thread, so drawing, preparing and disposing take one lock, and a disposed sheet draws nothing.
/// </remarks>
public sealed class SpriteSheet : IDisposable
{
    // A frame drawn at its size or larger is sampled from its own pixels: mipmaps would change nothing a player can see.
    // A smaller one blends its two nearest mipmaps (trilinear) on a GPU texture, where that costs next to nothing and never
    // pops between levels as the frame scales, and takes the nearest one on the software renderer, where blending costs
    // several times as much (a storm's 912 px band of clouds: about 7.5 ms a frame blended, 1.3 ms not; a skin drawn at a
    // tile's size: 0.36 ms, 0.04 ms).
    private static readonly SKSamplingOptions _blended = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    private static readonly SKSamplingOptions _nearestMipmap = new(SKFilterMode.Linear, SKMipmapMode.Nearest);
    private static readonly SKSamplingOptions _ownPixels = new(SKFilterMode.Linear, SKMipmapMode.None);

    private readonly Lock _gate = new();
    private readonly SKImage[] _pages;
    private readonly long _ownBytes;
    private readonly SKImage?[] _textures;
    private readonly SKPaint _fade = new() { IsAntialias = true };
    private GRRecordingContext? _textureContext;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteSheet"/> class from a grid image.
    /// </summary>
    /// <param name="image">The sheet image; the sheet takes ownership.</param>
    /// <param name="manifest">The manifest.</param>
    /// <exception cref="InvalidDataException">The image is not the size of the manifest's grid (columns × frame width
    /// by rows × frame height), or the manifest describes a trimmed sheet.</exception>
    public SpriteSheet(SKImage image, SpriteSheetManifest manifest)
        : this([image ?? throw new ArgumentNullException(nameof(image))], manifest)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteSheet"/> class from its images: a grid sheet's one image, or a
    /// trimmed sheet's pages in order.
    /// </summary>
    /// <param name="pages">The images; the sheet takes ownership.</param>
    /// <param name="manifest">The manifest.</param>
    /// <exception cref="InvalidDataException">The images don't match the manifest: a grid image not the size of its
    /// grid, or pages not the number and sizes the atlas gives.</exception>
    public SpriteSheet(IReadOnlyList<SKImage> pages, SpriteSheetManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(manifest);
        manifest.Validate();
        if (manifest.Atlas is { } atlas)
        {
            if (pages.Count != atlas.Pages.Length)
            {
                throw new InvalidDataException($"Sprite sheet '{manifest.Name}' has {pages.Count} pages; its atlas gives {atlas.Pages.Length}.");
            }

            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].Width != atlas.Pages[i].Width || pages[i].Height != atlas.Pages[i].Height)
                {
                    throw new InvalidDataException(
                        $"Sprite sheet '{manifest.Name}' page {i} is {pages[i].Width}x{pages[i].Height}; its atlas gives {atlas.Pages[i].Width}x{atlas.Pages[i].Height}.");
                }
            }
        }
        else
        {
            int width = manifest.Columns * manifest.FrameWidth;
            int height = manifest.SheetRows * manifest.FrameHeight;
            if (pages.Count != 1 || pages[0].Width != width || pages[0].Height != height)
            {
                string size = pages.Count == 1 ? $"{pages[0].Width}x{pages[0].Height}" : $"{pages.Count} images";
                throw new InvalidDataException($"Sprite sheet '{manifest.Name}' is {size}; its frame grid is {width}x{height}.");
            }
        }

        _pages = [.. pages];
        _textures = new SKImage?[_pages.Length];
        Manifest = manifest;
        _ownBytes = _pages.Sum(page => (long)page.Width * page.Height * SpriteSheetManifest.BytesPerPixel);
        SKRect covered = SKRect.Empty;
        for (int frame = 0; frame < manifest.FrameCount; frame++)
        {
            SKRect box = FrameBox(frame);
            if (!box.IsEmpty)
            {
                covered = covered.IsEmpty ? box : SKRect.Union(covered, box);
            }
        }

        DrawnBox = covered.IsEmpty ? SKRect.Create(0f, 0f, manifest.FrameWidth, manifest.FrameHeight) : covered;
    }

    /// <summary>Gets the manifest.</summary>
    public SpriteSheetManifest Manifest { get; }

    /// <summary>
    /// Gets the part of the frame box its frames draw in, in frame pixels: a trimmed sheet's boxes together, without the
    /// empty margins that keep its frames lined up; the whole box for a grid sheet.
    /// </summary>
    public SKRect DrawnBox { get; }

    /// <summary>Gets the first image to sample: the GPU texture when prepared, else the decoded image.</summary>
    public SKImage Image => PageImage(0);

    /// <summary>Gets the number of images: 1 for a grid sheet, the atlas's pages for a trimmed one.</summary>
    public int PageCount => _pages.Length;

    /// <summary>Gets the memory the decoded images take, as RGBA, the aura's masks included.</summary>
    public long DecodedBytes => _ownBytes + (Aura?.DecodedBytes ?? 0);

    /// <summary>
    /// Gets the sheet's enraged aura (its masks, drawn as a sheet of their own at the same target and tile size), or
    /// <see langword="null"/>.
    /// </summary>
    public SpriteSheet? Aura { get; private set; }

    /// <summary>Gets a value indicating whether the sheet has been disposed, so it draws nothing.</summary>
    public bool IsDisposed
    {
        get
        {
            lock (_gate)
            {
                return _disposed;
            }
        }
    }

    /// <summary>
    /// Loads a manifest and the images next to it, decoding them at once.
    /// </summary>
    /// <param name="manifestPath">The manifest path.</param>
    /// <returns>The sheet.</returns>
    /// <exception cref="InvalidDataException">The manifest is invalid, an image names no usable path, escapes the
    /// manifest's folder or cannot be decoded.</exception>
    public static SpriteSheet Load(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        string fullManifest = Path.GetFullPath(manifestPath);
        SpriteSheetManifest manifest = SpriteSheetManifest.Parse(File.ReadAllText(fullManifest));
        string folder = Path.GetDirectoryName(fullManifest) ?? throw new InvalidDataException("The manifest has no folder.");
        string[] files = manifest.Atlas is { } atlas ? [.. atlas.Pages.Select(page => page.File)] : [manifest.Image!];
        var images = new List<SKImage>(files.Length);
        try
        {
            images.AddRange(files.Select(file => Decode(folder, file)));
            var sheet = new SpriteSheet(images, manifest);
            if (manifest.AuraManifest() is { } auraManifest)
            {
                images = [.. auraManifest.Atlas!.Pages.Select(page => Decode(folder, page.File))];
                sheet.Aura = new SpriteSheet(images, auraManifest);
            }

            return sheet;
        }
        catch
        {
            foreach (SKImage image in images)
            {
                image.Dispose();
            }

            throw;
        }
    }

    /// <summary>
    /// Returns the source rectangle of a frame in its image (<see cref="FramePage"/>): a grid cell, or a trimmed frame's
    /// box on its page (empty for a frame with no pixels).
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>The frame's pixels in its image.</returns>
    public SKRect FrameRect(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, Manifest.FrameCount);
        if (Manifest.Atlas is { } atlas)
        {
            var entry = atlas.Frames[frame];
            return SKRect.Create(entry[1], entry[2], entry[3], entry[4]);
        }

        int column = frame % Manifest.Columns;
        int row = frame / Manifest.Columns;
        float left = column * Manifest.FrameWidth;
        float top = row * Manifest.FrameHeight;
        return new SKRect(left, top, left + Manifest.FrameWidth, top + Manifest.FrameHeight);
    }

    /// <summary>
    /// Returns the image a frame is on: 0 for a grid sheet, its page for a trimmed one.
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>The image's index.</returns>
    public int FramePage(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, Manifest.FrameCount);
        return Manifest.Atlas is { } atlas ? atlas.Frames[frame][0] : 0;
    }

    /// <summary>
    /// Returns where a frame's pixels sit in its frame box: the whole box for a grid sheet, the trimmed box at its offset
    /// for a trimmed one.
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>The box, in frame pixels.</returns>
    public SKRect FrameBox(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, Manifest.FrameCount);
        if (Manifest.Atlas is { } atlas)
        {
            var entry = atlas.Frames[frame];
            return SKRect.Create(entry[5], entry[6], entry[3], entry[4]);
        }

        return SKRect.Create(0f, 0f, Manifest.FrameWidth, Manifest.FrameHeight);
    }

    /// <summary>
    /// Returns where a frame lands: the pivot (or the anchor) on <paramref name="target"/>, scaled to the on-screen tile
    /// size.
    /// </summary>
    /// <param name="target">The target point (for example the tile center).</param>
    /// <param name="tileSize">The on-screen tile edge length; ignored when the manifest has no tile size.</param>
    /// <returns>The destination rectangle of the whole frame box.</returns>
    public SKRect Placement(SKPoint target, float tileSize)
    {
        float scale = Manifest.TileSizePx > 0f && tileSize > 0f ? tileSize / Manifest.TileSizePx : 1f;
        SKPoint anchor = Manifest.PlacementPoint;
        float left = target.X - (anchor.X * scale);
        float top = target.Y - (anchor.Y * scale);
        return new SKRect(left, top, left + (Manifest.FrameWidth * scale), top + (Manifest.FrameHeight * scale));
    }

    /// <summary>
    /// Returns where a frame lands over an on-screen tile: the manifest's tile rectangle on <paramref name="tile"/>, so the
    /// art's tile covers it exactly. A sheet without a tile rectangle is placed by its pivot or anchor on the tile's
    /// center (<see cref="Placement"/>).
    /// </summary>
    /// <param name="tile">The on-screen tile.</param>
    /// <returns>The destination rectangle of the whole frame box; the art's margins reach past the tile.</returns>
    public SKRect PlacementOnTile(SKRect tile)
    {
        if (Manifest.TileRect.IsDefaultOrEmpty)
        {
            return Placement(new SKPoint(tile.MidX, tile.MidY), Math.Min(tile.Width, tile.Height));
        }

        float scaleX = tile.Width / Manifest.TileRect[2];
        float scaleY = tile.Height / Manifest.TileRect[3];
        float left = tile.Left - (Manifest.TileRect[0] * scaleX);
        float top = tile.Top - (Manifest.TileRect[1] * scaleY);
        return new SKRect(left, top, left + (Manifest.FrameWidth * scaleX), top + (Manifest.FrameHeight * scaleY));
    }

    /// <summary>
    /// Draws one frame.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="frame">The zero-based frame.</param>
    /// <param name="target">The target point the anchor lands on.</param>
    /// <param name="tileSize">The on-screen tile edge length.</param>
    /// <param name="paint">An optional paint for opacity or blending.</param>
    public void Draw(SKCanvas canvas, int frame, SKPoint target, float tileSize, SKPaint? paint = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        SKRect destination = Placement(target, tileSize);
        lock (_gate)
        {
            if (!_disposed)
            {
                DrawFrame(canvas, frame, destination, paint);
            }
        }
    }

    /// <summary>
    /// Draws a clip's frame into a destination: one frame, or during a crossfade both, each at its share of the opacity.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="frame">The frame to draw, as a timeline gives it.</param>
    /// <param name="destination">Where the whole frame box lands (see <see cref="PlacementOnTile"/> and <see cref="Placement"/>).</param>
    /// <param name="opacity">The overall opacity, from 0 to 1.</param>
    public void Draw(SKCanvas canvas, SpriteFrame frame, SKRect destination, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        float alpha = Math.Clamp(opacity, 0f, 1f);
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (frame.IsBlending)
            {
                DrawFaded(canvas, frame.Frame, destination, alpha * (1f - frame.Blend));
                DrawFaded(canvas, frame.Next, destination, alpha * frame.Blend);
                return;
            }

            DrawFaded(canvas, frame.Frame, destination, alpha);
        }
    }

    /// <summary>
    /// Draws part of a frame: a region of its frame box, in frame pixels, into a destination (the pieces of a frame cut
    /// up and laid out on their own, as the Anchor's chain border is). A trimmed frame's margins draw nothing.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="frame">The zero-based frame.</param>
    /// <param name="region">The part of the frame box, in frame pixels.</param>
    /// <param name="destination">Where that part lands.</param>
    /// <param name="paint">An optional paint for opacity or blending.</param>
    public void DrawRegion(SKCanvas canvas, int frame, SKRect region, SKRect destination, SKPaint? paint = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (region.Width <= 0f || region.Height <= 0f || destination.Width <= 0f || destination.Height <= 0f)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            SKRect box = FrameBox(frame);
            SKRect part = SKRect.Intersect(region, box);
            if (part.Width <= 0f || part.Height <= 0f)
            {
                return;
            }

            float scaleX = destination.Width / region.Width;
            float scaleY = destination.Height / region.Height;
            SKRect page = FrameRect(frame);
            var source = SKRect.Create(page.Left + (part.Left - box.Left), page.Top + (part.Top - box.Top), part.Width, part.Height);
            var target = new SKRect(
                destination.Left + ((part.Left - region.Left) * scaleX),
                destination.Top + ((part.Top - region.Top) * scaleY),
                destination.Left + ((part.Right - region.Left) * scaleX),
                destination.Top + ((part.Bottom - region.Top) * scaleY));
            int index = FramePage(frame);
            canvas.DrawImage(PageImage(index), source, target, SamplingFor(_textures[index] is not null, IsMinified(canvas, source, target)), paint);
        }
    }

    /// <summary>
    /// Uploads the sheet's images once to the host's GPU context so drawing never re-uploads.
    /// </summary>
    /// <param name="gpu">The GPU context, or <see langword="null"/> for raster.</param>
    public void PrepareFor(GRRecordingContext? gpu)
    {
        lock (_gate)
        {
            if (_disposed || ReferenceEquals(gpu, _textureContext))
            {
                return;
            }

            for (int i = 0; i < _pages.Length; i++)
            {
                _textures[i]?.Dispose();
                _textures[i] = gpu is GRContext context ? _pages[i].ToTextureImage(context, true) : null;
            }

            _textureContext = gpu;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int i = 0; i < _pages.Length; i++)
            {
                _textures[i]?.Dispose();
                _textures[i] = null;
                _pages[i].Dispose();
            }

            _fade.Dispose();
            Aura?.Dispose();
        }
    }

    /// <summary>
    /// Gets how a frame is sampled.
    /// </summary>
    /// <param name="onGpu">Whether its page is a GPU texture.</param>
    /// <param name="minified">Whether it is drawn smaller than its pixels on screen.</param>
    /// <returns>The sampling.</returns>
    internal static SKSamplingOptions SamplingFor(bool onGpu, bool minified)
    {
        if (!minified)
        {
            return _ownPixels;
        }

        return onGpu ? _blended : _nearestMipmap;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates SKData.Create and SKImage.FromEncodedData as non-null, but they return null on failure.")]
    private static SKImage Decode(string folder, string file)
    {
        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(folder, file));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new InvalidDataException($"Sprite sheet image '{file}' is not a usable file name.", ex);
        }

        if (!path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Sprite sheet image '{file}' is outside the manifest folder.");
        }

        using SKData data = SKData.Create(path)
            ?? throw new InvalidDataException($"Sprite sheet image '{path}' could not be read.");
        SKImage encoded = SKImage.FromEncodedData(data)
            ?? throw new InvalidDataException($"Sprite sheet image '{path}' could not be decoded.");

        // Decoded now, once: drawing a lazily decoded image could decode it again whenever Skia's cache lets it go.
        SKImage? decoded = encoded.ToRasterImage(ensurePixelData: true);
        if (!ReferenceEquals(decoded, encoded))
        {
            encoded.Dispose();
        }

        return decoded ?? throw new InvalidDataException($"Sprite sheet image '{path}' could not be decoded.");
    }

    private static SKRect InFrame(SKRect destination, SKRect box, SpriteSheetManifest manifest)
    {
        float scaleX = destination.Width / manifest.FrameWidth;
        float scaleY = destination.Height / manifest.FrameHeight;
        return new SKRect(
            destination.Left + (box.Left * scaleX),
            destination.Top + (box.Top * scaleY),
            destination.Left + (box.Right * scaleX),
            destination.Top + (box.Bottom * scaleY));
    }

    // Whether a frame lands smaller than its pixels on the screen, the canvas's scale (the display's, the UI's) counted.
    private static bool IsMinified(SKCanvas canvas, SKRect source, SKRect target)
    {
        SKMatrix matrix = canvas.TotalMatrix;
        float scaleX = MathF.Sqrt((matrix.ScaleX * matrix.ScaleX) + (matrix.SkewY * matrix.SkewY));
        float scaleY = MathF.Sqrt((matrix.SkewX * matrix.SkewX) + (matrix.ScaleY * matrix.ScaleY));
        return target.Width * scaleX < source.Width || target.Height * scaleY < source.Height;
    }

    private SKImage PageImage(int page) => _textures[page] ?? _pages[page];

    private void DrawFrame(SKCanvas canvas, int frame, SKRect destination, SKPaint? paint)
    {
        SKRect box = FrameBox(frame);
        if (box.Width <= 0f || box.Height <= 0f)
        {
            return;
        }

        SKRect source = FrameRect(frame);
        SKRect target = InFrame(destination, box, Manifest);
        int page = FramePage(frame);
        canvas.DrawImage(PageImage(page), source, target, SamplingFor(_textures[page] is not null, IsMinified(canvas, source, target)), paint);
    }

    private void DrawFaded(SKCanvas canvas, int frame, SKRect destination, float alpha)
    {
        if (alpha <= 0f)
        {
            return;
        }

        if (alpha >= 1f)
        {
            DrawFrame(canvas, frame, destination, null);
            return;
        }

        _fade.Color = SKColors.White.WithAlpha((byte)Math.Round(alpha * byte.MaxValue));
        DrawFrame(canvas, frame, destination, _fade);
    }
}
