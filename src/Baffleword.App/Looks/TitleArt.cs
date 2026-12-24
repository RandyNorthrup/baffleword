// <copyright file="TitleArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;
using Baffleword.Fx.Scenes;

/// <summary>
/// One theme variant of a look's title: its layout, the frame of its scene (so the sprites crop with it) and its
/// sprites, each decoded the first time the title draws it. Only the sprites on show are decoded: a spot's stand-in is
/// never loaded while its prop shows. Disposing it frees what was decoded; the look service does that when the look
/// is swapped out. UI thread only.
/// </summary>
public sealed class TitleArt : IDisposable
{
    private readonly Func<string, IImage> _load;
    private readonly Dictionary<string, IImage> _loaded = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="TitleArt"/> class.
    /// </summary>
    /// <param name="definition">The title as the look describes it.</param>
    /// <param name="variant">The theme variant the art is for.</param>
    /// <param name="sceneLayout">The layout of the look's scenes, which the title scene is drawn with.</param>
    /// <param name="load">Decodes one sprite file.</param>
    public TitleArt(LookTitleDefinition definition, LookVariant variant, SceneLayout sceneLayout, Func<string, IImage> load)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(sceneLayout);
        ArgumentNullException.ThrowIfNull(load);
        if (!definition.Shadows.TryGetValue(variant, out LookTitleShadow? shadow))
        {
            throw new ArgumentException($"The title has no {LookNames.Of(variant)} shadow.", nameof(variant));
        }

        Definition = definition;
        Variant = variant;
        SceneLayout = sceneLayout;
        Shadow = shadow;
        _load = load;
    }

    /// <summary>Gets the title as the look describes it.</summary>
    public LookTitleDefinition Definition { get; }

    /// <summary>Gets the look's illustrated wordmark, decoded when the title opens.</summary>
    public IImage Wordmark => Image(Definition.Logo);

    /// <summary>Gets the theme variant the art is for.</summary>
    public LookVariant Variant { get; }

    /// <summary>
    /// Gets the layout the title scene is drawn with (its safe area and drift margin), so the sprites are placed with the
    /// painting's own crop.
    /// </summary>
    public SceneLayout SceneLayout { get; }

    /// <summary>Gets the contact shadow of this variant.</summary>
    public LookTitleShadow Shadow { get; }

    /// <summary>Gets the number of sprites decoded so far.</summary>
    public int LoadedCount => _loaded.Count;

    /// <summary>Gets a value indicating whether the decoded sprites have been freed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>
    /// Gets a sprite's picture, decoding it the first time.
    /// </summary>
    /// <param name="item">The sprite.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ObjectDisposedException">The art has been freed.</exception>
    public IImage Image(LookTitleItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(_disposed, this);
        string path = item.Image.For(Variant);
        if (!_loaded.TryGetValue(path, out IImage? image))
        {
            image = _load(path);
            _loaded[path] = image;
        }

        return image;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (IImage image in _loaded.Values)
        {
            (image as IDisposable)?.Dispose();
        }

        _loaded.Clear();
    }
}
