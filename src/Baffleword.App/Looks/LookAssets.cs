// <copyright file="LookAssets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Baffleword.Fx.Scenes;

/// <summary>
/// One showing of a look: its pictures, loaded once, and the resource dictionary that hands them (with its color
/// tokens) to every screen. Disposing it frees the pictures; the look service does that as soon as the next look's
/// dictionary has replaced this one, so swapping looks never leaks.
/// </summary>
public sealed class LookAssets : IDisposable
{
    // The glow's opacity for a look without celebration settings (the middle of UI-6's 0.6 to 0.8).
    private const double DefaultGlowOpacity = 0.7;

    private readonly List<FrameSkin> _frames = [];
    private readonly List<SceneAsset> _scenes = [];
    private readonly List<TitleArt> _titles = [];
    private bool _disposed;

    private LookAssets(LookDefinition look, LookDefinition? tileLook, bool mastery)
    {
        Look = look;
        TileLook = tileLook;
        Mastery = mastery;
    }

    /// <summary>Gets the equipped tile art, or null for this look's native tiles.</summary>
    public LookDefinition? TileLook { get; }

    /// <summary>Gets a value indicating whether the earned gold artwork is equipped.</summary>
    public bool Mastery { get; }

    /// <summary>Gets the look.</summary>
    public LookDefinition Look { get; }

    /// <summary>Gets the dictionary screens bind to while the look shows.</summary>
    public ResourceDictionary Resources { get; } = new();

    /// <summary>Gets every frame skin loaded for the look.</summary>
    public IReadOnlyList<FrameSkin> Frames => _frames;

    /// <summary>Gets every scene prepared for the look.</summary>
    public IReadOnlyList<SceneAsset> Scenes => _scenes;

    /// <summary>Gets the title art prepared for the look, one per variant (none when the look has no title).</summary>
    public IReadOnlyList<TitleArt> Titles => _titles;

    /// <summary>Gets a value indicating whether the pictures have been freed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>
    /// Loads a look's pictures and builds its resource dictionary: for the light and the dark theme, every frame, every
    /// room's scene (the main scene where a room has none of its own) and every color token, from the look's variant
    /// for that theme (its only variant in both themes when it has one).
    /// </summary>
    /// <param name="look">The look.</param>
    /// <param name="loader">Loads the pictures.</param>
    /// <param name="tileLook">Optional earned style supplying the three dice frames and their lettering colors.</param>
    /// <param name="mastery">Use the selected world's gold mastery finish.</param>
    /// <returns>The assets; the caller owns them.</returns>
    public static LookAssets Load(LookDefinition look, ILookAssetLoader loader, LookDefinition? tileLook = null, bool mastery = false)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(loader);
        var assets = new LookAssets(look, tileLook, mastery);
        try
        {
            Dictionary<LookVariant, ResourceDictionary> byVariant = [];
            foreach (LookVariant variant in look.Variants)
            {
                byVariant[variant] = assets.BuildVariant(variant, loader);
            }

            ResourceDictionary light = byVariant[look.VariantFor(LookVariant.Light)];
            ResourceDictionary dark = byVariant[look.VariantFor(LookVariant.Dark)];
            assets.Resources.ThemeDictionaries[ThemeVariant.Light] = light;

            // A dictionary belongs to one owner, so a look with one variant gives the dark theme a dictionary of its own
            // holding the same pictures, scenes and brushes.
            assets.Resources.ThemeDictionaries[ThemeVariant.Dark] = ReferenceEquals(dark, light) ? CopyOf(light) : dark;
            assets.Resources[LookResourceKeys.Id] = look.Id;
            return assets;
        }
        catch
        {
            assets.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (FrameSkin frame in _frames)
        {
            frame.Dispose();
        }

        foreach (SceneAsset scene in _scenes)
        {
            scene.Dispose();
        }

        foreach (TitleArt title in _titles)
        {
            title.Dispose();
        }
    }

    /// <summary>Loads an earned tile finish without loading another scene or creature pack.</summary>
    /// <param name="look">Source world.</param>
    /// <param name="slot">Normal, lit or selected.</param>
    /// <param name="variant">Current theme.</param>
    /// <param name="mastery">Whether to use the world's gold mastery artwork.</param>
    /// <param name="loader">Frame loader.</param>
    /// <returns>The owned skin.</returns>
    internal static FrameSkin LoadTileFrame(LookDefinition look, LookFrameSlot slot, LookVariant variant, bool mastery, ILookAssetLoader loader)
    {
        LookVariant faceVariant = look.VariantFor(variant);
        LookFrameDefinition frame = look.Frames[slot];
        if (mastery)
        {
            string state = slot switch { LookFrameSlot.TileSelected => "selected", LookFrameSlot.TileLit => "lit", _ => "normal" };
            string path = Path.Combine(Path.GetDirectoryName(frame.Image.For(faceVariant))!, $"mastery-{state}.png");
            var images = new LookImageSet(new Dictionary<LookVariant, string> { [faceVariant] = path });
            frame = new LookFrameDefinition(
                slot,
                images,
                new Dictionary<FrameStateImage, LookImageSet>(),
                new Avalonia.PixelSize(192, 192),
                new Avalonia.Thickness(20),
                frame.Padding,
                2,
                frame.Edges,
                frame.Center);
        }

        return loader.LoadFrame(frame, faceVariant);
    }

    private static ResourceDictionary CopyOf(ResourceDictionary source)
    {
        var copy = new ResourceDictionary();
        foreach (KeyValuePair<object, object?> entry in source)
        {
            copy[entry.Key] = entry.Value;
        }

        return copy;
    }

    // The shared celebration set in the look's colourway and glow (the menu look, which never celebrates, takes the
    // crimson default). The loader owns the pictures, so these assets never free them.
    private void AddCelebration(ResourceDictionary resources, CelebrationArt? art)
    {
        LookCelebration celebration = Look.Celebration ?? new LookCelebration(CelebrationColourway.Crimson, DefaultGlowOpacity);
        RibbonArt? ribbon = art?.Ribbons[celebration.Colourway];
        resources[LookResourceKeys.Medallion] = art?.Medallion;
        resources[LookResourceKeys.MedallionGlow] = art?.MedallionGlow;
        resources[LookResourceKeys.GlowOpacity] = celebration.GlowOpacity;
        resources[LookResourceKeys.Ribbon] = ribbon;
        resources[LookResourceKeys.RibbonText] = new ImmutableSolidColorBrush(ribbon?.Text ?? Colors.White);
        resources[LookResourceKeys.Rosette] = art?.Rosettes[celebration.Colourway];
        resources[LookResourceKeys.Confetti] = art?.ConfettiFrames ?? [];
    }

    private ResourceDictionary BuildVariant(LookVariant variant, ILookAssetLoader loader)
    {
        var resources = new ResourceDictionary();
        foreach ((LookFrameSlot slot, LookFrameDefinition frame) in Look.Frames)
        {
            bool replace = TileLook is not null && slot is LookFrameSlot.TileNormal or LookFrameSlot.TileSelected or LookFrameSlot.TileLit;
            FrameSkin skin = replace ? LoadTileFrame(TileLook!, slot, variant, Mastery, loader) : loader.LoadFrame(frame, variant);
            _frames.Add(skin);
            resources[LookResourceKeys.Frame(slot)] = skin;
        }

        string prefix = $"{Look.Id}/{LookNames.Of(variant)}";
        SceneAsset main = loader.CreateScene(Look, Look.Scene.Image, Look.Scene.Depth, variant, prefix);
        _scenes.Add(main);
        resources[LookResourceKeys.Scene] = main;
        foreach (LookRoom room in Enum.GetValues<LookRoom>())
        {
            SceneAsset scene = main;
            if (Look.Scene.Rooms.TryGetValue(room, out (LookImageSet Image, LookImageSet? Depth) own))
            {
                scene = loader.CreateScene(Look, own.Image, own.Depth, variant, $"{prefix}/{room}");
                _scenes.Add(scene);
            }

            resources[LookResourceKeys.RoomScene(room)] = scene;
        }

        // Every look provides the key, so a title screen showing a look without a title falls back to its wordmark.
        TitleArt? title = null;
        if (Look.Title is { } definition)
        {
            title = loader.CreateTitle(Look, definition, variant);
            _titles.Add(title);
        }

        resources[LookResourceKeys.Title] = title;
        AddCelebration(resources, loader.LoadCelebration());

        IReadOnlyDictionary<string, Color> colors = LookColorTokens.Complete(Look.Colors[variant]);
        foreach ((string token, Color color) in colors)
        {
            Color ink = TileLook is not null && token is "TileText" or "TileTextHalo" or "SelectedTileText" or "SelectedTileTextHalo"
                ? TileLook.Colors[TileLook.VariantFor(variant)][token] : color;
            if (Mastery && token is "TileText" or "SelectedTileText" or "TileTextHalo" or "SelectedTileTextHalo")
            {
                // The traced die turns sky blue, so its letter's halo does too.
                ink = token switch
                {
                    "TileTextHalo" => Color.FromRgb(252, 235, 184),
                    "SelectedTileTextHalo" => Color.FromRgb(226, 246, 255),
                    _ => Color.FromRgb(43, 27, 12),
                };
            }

            resources[LookColorTokens.ResourceKey(token)] = new ImmutableSolidColorBrush(ink);
        }

        resources[LookResourceKeys.HeadingFill] = new ImmutableLinearGradientBrush(
            [new ImmutableGradientStop(0, colors["HeadingFillTop"]), new ImmutableGradientStop(1, colors["HeadingFillBottom"])],
            startPoint: new Avalonia.RelativePoint(0.5, 0, Avalonia.RelativeUnit.Relative),
            endPoint: new Avalonia.RelativePoint(0.5, 1, Avalonia.RelativeUnit.Relative));
        return resources;
    }
}
