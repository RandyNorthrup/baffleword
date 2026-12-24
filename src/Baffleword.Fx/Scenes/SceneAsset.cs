// <copyright file="SceneAsset.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

using System.Collections.Immutable;
using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// A scene a living scene can show: where its pictures come from, how it sits on the screen, its tint and its ambient
/// particles (a preset, or a look's own layers drawn from its particle sheet). The pictures are decoded the first time a
/// scene is shown and kept while the asset lives; disposing the asset (when its look is swapped out) lets go of them,
/// and they are freed as soon as no scene still draws them.
/// </summary>
public sealed class SceneAsset : IDisposable
{
    private readonly Func<SceneTextures> _decode;
    private readonly Func<SceneTextures>? _decodeLarge;
    private readonly object _gate = new();
    private SceneTextures? _textures;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneAsset"/> class with an ambient preset.
    /// </summary>
    /// <param name="name">A name for logs and diagnostics, for example "tabletop/light/title".</param>
    /// <param name="decode">Decodes the pictures; called once, the first time the scene is shown.</param>
    /// <param name="layout">How the scene sits on the screen.</param>
    /// <param name="tint">The color laid softly behind the content area (transparent for none).</param>
    /// <param name="ambientPresetId">The ambient particle preset, or <see langword="null"/> for none.</param>
    /// <param name="decodeLarge">Optional higher-resolution painting for large displays.</param>
    public SceneAsset(string name, Func<SceneTextures> decode, SceneLayout layout, SKColor tint, string? ambientPresetId, Func<SceneTextures>? decodeLarge = null)
        : this(name, decode, layout, tint, ambientPresetId, [], decodeLarge)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneAsset"/> class with a look's own ambient layers, drawn from the
    /// particle sheet its pictures decode.
    /// </summary>
    /// <param name="name">A name for logs and diagnostics, for example "verdant-meadow/light".</param>
    /// <param name="decode">Decodes the pictures and the particle sheet; called once, the first time the scene is shown.</param>
    /// <param name="layout">How the scene sits on the screen.</param>
    /// <param name="tint">The color laid softly behind the content area (transparent for none).</param>
    /// <param name="ambientLayers">The ambient layers; at least one.</param>
    /// <param name="decodeLarge">Optional higher-resolution painting for large displays.</param>
    public SceneAsset(string name, Func<SceneTextures> decode, SceneLayout layout, SKColor tint, ImmutableArray<FxAmbientSpec> ambientLayers, Func<SceneTextures>? decodeLarge = null)
        : this(name, decode, layout, tint, null, ambientLayers.IsDefaultOrEmpty ? throw new ArgumentException("A look's ambience has at least one layer.", nameof(ambientLayers)) : ambientLayers, decodeLarge)
    {
    }

    private SceneAsset(string name, Func<SceneTextures> decode, SceneLayout layout, SKColor tint, string? ambientPresetId, ImmutableArray<FxAmbientSpec> ambientLayers, Func<SceneTextures>? decodeLarge)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentNullException.ThrowIfNull(layout);
        Name = name;
        _decode = decode;
        _decodeLarge = decodeLarge;
        Layout = layout;
        Tint = tint;
        AmbientPresetId = ambientPresetId;
        AmbientLayers = ambientLayers;
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets how the scene sits on the screen.</summary>
    public SceneLayout Layout { get; }

    /// <summary>Gets the content-area tint.</summary>
    public SKColor Tint { get; }

    /// <summary>Gets the ambient particle preset, or <see langword="null"/> (none, or the look's own layers).</summary>
    public string? AmbientPresetId { get; }

    /// <summary>Gets the look's own ambient layers, drawn from its particle sheet; empty for a preset or none.</summary>
    public ImmutableArray<FxAmbientSpec> AmbientLayers { get; }

    /// <summary>Gets a value indicating whether this painting also has a large-display master.</summary>
    public bool HasLargePainting => _decodeLarge is not null;

    /// <summary>Gets a value indicating whether the pictures have been decoded.</summary>
    public bool IsDecoded
    {
        get
        {
            lock (_gate)
            {
                return _textures is not null;
            }
        }
    }

    /// <summary>Gets a value indicating whether the asset has been disposed.</summary>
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
    /// Gets the decoded pictures, or <see langword="null"/> before the scene was first shown; for tests and diagnostics.
    /// </summary>
    public SceneTextures? DecodedTextures
    {
        get
        {
            lock (_gate)
            {
                return _textures;
            }
        }
    }

    /// <summary>
    /// Takes a hold on the pictures, decoding them the first time.
    /// </summary>
    /// <returns>The lease; dispose it to let go.</returns>
    /// <exception cref="ObjectDisposedException">The asset has been disposed.</exception>
    public SceneTextureLease Acquire()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _textures ??= _decode();
            return new SceneTextureLease(_textures.Retain(), this);
        }
    }

    /// <summary>Loads a large painting for one viewer. Leaving the scene releases its high-resolution textures.</summary>
    /// <returns>The viewer's lease, or the base painting when there is no larger master.</returns>
    public SceneTextureLease AcquireLarge()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _decodeLarge is null ? Acquire() : new SceneTextureLease(_decodeLarge(), this);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SceneTextures? textures;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            textures = _textures;
        }

        // The asset's own hold; leases still drawing keep the pictures until they let go.
        textures?.Release();
    }
}
