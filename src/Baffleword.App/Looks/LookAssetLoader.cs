// <copyright file="LookAssetLoader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Baffleword.Fx.Scenes;
using Microsoft.Extensions.Logging;
using SkiaSharp;

/// <summary>
/// Loads a look's pictures from its folder: each frame's art decoded once (with a tint of the normal art for each
/// state that ships no art of its own) and each scene prepared to decode when first shown.
/// </summary>
public sealed class LookAssetLoader : ILookAssetLoader
{
    private const int BytesPerPixel = 4;

    private static readonly (FrameVisualState State, FrameArt Own, FrameArt Tint)[] _tints =
    [
        (FrameVisualState.Hover, FrameArt.Hover, FrameArt.HoverTint),
        (FrameVisualState.Pressed, FrameArt.Pressed, FrameArt.PressedTint),
        (FrameVisualState.Disabled, FrameArt.Disabled, FrameArt.DisabledTint),
        (FrameVisualState.Unavailable, FrameArt.Disabled, FrameArt.UnavailableTint),
    ];

    // The heading's color on each colourway's ribbon band.
    private static readonly Color _onCrimson = Color.FromRgb(0xFF, 0xF6, 0xE3);
    private static readonly Color _onGold = Color.FromRgb(0x3A, 0x23, 0x06);

    private readonly ILogger<LookAssetLoader> _logger;
    private readonly string _celebrationFolder;
    private readonly Lock _celebrationLock = new();
    private CelebrationArt? _celebration;
    private bool _celebrationRead;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookAssetLoader"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="celebrationFolder">The celebration set's folder; <c>Assets/Celebration</c> next to the game when
    /// <see langword="null"/>.</param>
    public LookAssetLoader(ILogger<LookAssetLoader> logger, string? celebrationFolder = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _celebrationFolder = celebrationFolder ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Celebration");
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "Every picture passes to the skin, which owns and disposes it; on failure the catch disposes the ones loaded so far.")]
    public FrameSkin LoadFrame(LookFrameDefinition frame, LookVariant variant)
    {
        ArgumentNullException.ThrowIfNull(frame);
        Dictionary<FrameArt, IImage> art = [];
        try
        {
            var normal = new Bitmap(frame.Image.For(variant));
            art[FrameArt.Normal] = normal;
            foreach ((FrameStateImage state, LookImageSet image) in frame.States)
            {
                art[ArtOf(state)] = new Bitmap(image.For(variant));
            }

            foreach ((FrameVisualState state, FrameArt own, FrameArt tint) in _tints)
            {
                if (!art.ContainsKey(own) && Tinted(normal, state) is { } tinted)
                {
                    art[tint] = tinted;
                }
            }

            return new FrameSkin(frame.Slot, art, frame.ImageSize, frame.Insets, frame.Padding, frame.Scale, frame.Edges, frame.Center);
        }
        catch
        {
            foreach (IImage image in art.Values)
            {
                (image as IDisposable)?.Dispose();
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public SceneAsset CreateScene(LookDefinition look, LookImageSet image, LookImageSet? depth, LookVariant variant, string name)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(image);
        string imagePath = image.For(variant);
        string? depthPath = depth?.For(variant);
        LookParticles? particles = look.Particles;
        string? sheetPath = particles?.Image.For(variant);
        Color tint = look.Scene.Tint.TryGetValue(variant, out Color own) ? own : Colors.Transparent;
        var skiaTint = new SKColor(tint.R, tint.G, tint.B, tint.A);
        string largePath = Path.Combine(Path.GetDirectoryName(imagePath)!, "large", Path.GetFileNameWithoutExtension(imagePath) + ".jpg");
        Func<SceneTextures>? decodeLarge = File.Exists(largePath) ? () => Decode(largePath) : null;
        SceneTextures Decode(string painting)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Decoding scene {Scene}", name);
            }

            return SceneTextures.Decode(
                File.ReadAllBytes(painting),
                depthPath is null ? null : File.ReadAllBytes(depthPath),
                particles is null || sheetPath is null ? null : new ParticleSheetSource(File.ReadAllBytes(sheetPath), particles.Columns, particles.Rows));
        }

        if (look.Scene.Rooms.TryGetValue(LookRoom.Title, out var title) && ReferenceEquals(image, title.Image))
        {
            // Keep the players' faces and the traced word in view as the lodge crops to a compact window.
            SceneLayout lodge = look.Scene.Layout with { SafeArea = new Fx.FxRect(0.36f, 0.22f, 0.54f, 0.66f), DepthOfField = 0 };
            return new SceneAsset(name, () => Decode(imagePath), lodge, SKColors.Transparent, look.AmbientPresetId, decodeLarge);
        }

        // A look with its own particles runs them from its sheet; any other names an ambient preset.
        return particles is null
            ? new SceneAsset(name, () => Decode(imagePath), look.Scene.Layout, skiaTint, look.AmbientPresetId, decodeLarge)
            : new SceneAsset(name, () => Decode(imagePath), look.Scene.Layout, skiaTint, LookAmbient.Layers(look.Id, particles), decodeLarge);
    }

    /// <inheritdoc/>
    public TitleArt CreateTitle(LookDefinition look, LookTitleDefinition title, LookVariant variant)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(title);
        return new TitleArt(title, variant, look.Scene.Layout, path =>
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Decoding title sprite {Sprite}", Path.GetFileName(path));
            }

            return new Bitmap(path);
        });
    }

    /// <inheritdoc/>
    public IImage LoadThumbnail(LookDefinition look)
    {
        ArgumentNullException.ThrowIfNull(look);
        LookImageSet thumbnail = look.Scene.Thumbnail ?? throw new ArgumentException($"Look '{look.Id}' has no thumbnail.", nameof(look));
        return new Bitmap(thumbnail.For(look.VariantFor(LookVariant.Light)));
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A celebration set that cannot be read must never stop the results; they show without it and the error is logged.")]
    public CelebrationArt? LoadCelebration()
    {
        lock (_celebrationLock)
        {
            if (_celebrationRead)
            {
                return _celebration;
            }

            _celebrationRead = true;
            try
            {
                _celebration = ReadCelebration(_celebrationFolder);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Could not read the celebration set from {Folder}; results show without it", _celebrationFolder);
            }

            return _celebration;
        }
    }

    // Reads celebration.json and its pictures; the confetti sheet is cut into its frames.
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The pictures pass to the set, which the loader keeps for the game's lifetime.")]
    private static CelebrationArt ReadCelebration(string folder)
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "celebration.json")));
        System.Text.Json.JsonElement root = document.RootElement;
        Bitmap Open(string name) => new(Path.Combine(folder, name));
        var ribbons = new Dictionary<CelebrationColourway, RibbonArt>();
        var rosettes = new Dictionary<CelebrationColourway, IImage>();
        foreach (CelebrationColourway colourway in Enum.GetValues<CelebrationColourway>())
        {
            string name = colourway == CelebrationColourway.Gold ? "gold" : "crimson";
            System.Text.Json.JsonElement ribbon = root.GetProperty("ribbons").GetProperty(name);
            System.Text.Json.JsonElement insets = ribbon.GetProperty("insets");
            ribbons[colourway] = new RibbonArt(
                Open(ribbon.GetProperty("image").GetString()!),
                insets[0].GetDouble(),
                insets[1].GetDouble(),
                colourway == CelebrationColourway.Gold ? _onGold : _onCrimson);
            rosettes[colourway] = Open(root.GetProperty("rosettes").GetProperty(name).GetString()!);
        }

        System.Text.Json.JsonElement confetti = root.GetProperty("confetti");
        Bitmap sheet = Open(confetti.GetProperty("image").GetString()!);
        int columns = confetti.GetProperty("columns").GetInt32();
        int rows = confetti.GetProperty("rows").GetInt32();
        int cellWidth = sheet.PixelSize.Width / columns;
        int cellHeight = sheet.PixelSize.Height / rows;
        List<IImage> frames = [];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                frames.Add(new CroppedBitmap(sheet, new PixelRect(column * cellWidth, row * cellHeight, cellWidth, cellHeight)));
            }
        }

        return new CelebrationArt(
            Open(root.GetProperty("medallion").GetString()!),
            Open(root.GetProperty("medallionGlow").GetString()!),
            ribbons,
            rosettes,
            frames);
    }

    private static FrameArt ArtOf(FrameStateImage state) => state switch
    {
        FrameStateImage.Hover => FrameArt.Hover,
        FrameStateImage.Pressed => FrameArt.Pressed,
        FrameStateImage.Disabled => FrameArt.Disabled,
        _ => FrameArt.Focus,
    };

    private Bitmap? Tinted(Bitmap source, FrameVisualState state)
    {
        if (source.Format is not { } format || (format != PixelFormats.Bgra8888 && format != PixelFormats.Rgba8888))
        {
            _logger.LogWarning("Frame art in {Format} cannot be tinted; the {State} state shows the normal art", source.Format, state);
            return null;
        }

        PixelSize size = source.PixelSize;
        int stride = size.Width * BytesPerPixel;
        byte[] pixels = new byte[stride * size.Height];
        GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            source.CopyPixels(new PixelRect(size), pinned.AddrOfPinnedObject(), pixels.Length, stride);
            AlphaFormat alpha = source.AlphaFormat ?? AlphaFormat.Premul;
            FrameTint.Apply(pixels, state, redFirst: format == PixelFormats.Rgba8888, premultiplied: alpha != AlphaFormat.Unpremul);
            return new Bitmap(format, alpha, pinned.AddrOfPinnedObject(), size, source.Dpi, stride);
        }
        finally
        {
            pinned.Free();
        }
    }
}
