// <copyright file="SceneTextureLease.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// One holder's hold on a scene's textures. Disposing it lets go (once); the render thread disposes the lease of the
/// scene it stops drawing.
/// </summary>
public sealed class SceneTextureLease : IDisposable
{
    private SceneTextures? _textures;

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneTextureLease"/> class.
    /// </summary>
    /// <param name="textures">The textures, already retained for this lease.</param>
    /// <param name="asset">The scene the textures belong to.</param>
    internal SceneTextureLease(SceneTextures textures, SceneAsset asset)
    {
        _textures = textures;
        Asset = asset;
    }

    /// <summary>Gets the scene the textures belong to.</summary>
    public SceneAsset Asset { get; }

    /// <summary>Gets the textures.</summary>
    /// <exception cref="ObjectDisposedException">The lease has been disposed.</exception>
    public SceneTextures Textures => _textures ?? throw new ObjectDisposedException(nameof(SceneTextureLease));

    /// <inheritdoc/>
    public void Dispose() => Interlocked.Exchange(ref _textures, null)?.Release();
}
