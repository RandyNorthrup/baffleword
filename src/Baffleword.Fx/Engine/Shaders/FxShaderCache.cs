// <copyright file="FxShaderCache.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Caches built shader instances by effect and quantized parameters, so steady-state frames reuse shaders instead of
/// rebuilding (and allocating) them. A hit never allocates; the cache resets when it grows past its bound.
/// </summary>
internal sealed class FxShaderCache : IDisposable
{
    private const int MaxEntries = 512;

    private readonly Dictionary<CacheKey, SKShader> _shaders = [];

    /// <summary>Gets the number of cached shaders.</summary>
    public int Count => _shaders.Count;

    /// <summary>
    /// Returns the shader for an effect and parameters, building it on a miss.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <param name="quantized">Parameters already passed through <see cref="FxShaderParameters.Quantized"/>.</param>
    /// <returns>The cached shader; owned by the cache.</returns>
    public SKShader Get(IFxShaderEffect effect, in FxShaderParameters quantized)
    {
        var key = new CacheKey(effect, quantized);
        if (_shaders.TryGetValue(key, out SKShader? shader))
        {
            return shader;
        }

        if (_shaders.Count >= MaxEntries)
        {
            Clear();
        }

        shader = effect.CreateShader(in quantized);
        _shaders[key] = shader;
        return shader;
    }

    /// <summary>
    /// Disposes every cached shader.
    /// </summary>
    public void Clear()
    {
        foreach (SKShader shader in _shaders.Values)
        {
            shader.Dispose();
        }

        _shaders.Clear();
    }

    /// <inheritdoc/>
    public void Dispose() => Clear();

    private readonly record struct CacheKey(IFxShaderEffect Effect, FxShaderParameters Parameters);
}
