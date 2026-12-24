// <copyright file="FxShaderLibrary.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The registered shader effects. Later modes plug in their own effects (frost, melt, ripple) with
/// <see cref="Register"/>; the library owns and disposes everything registered.
/// </summary>
public sealed class FxShaderLibrary : IDisposable
{
    private readonly Dictionary<string, IFxShaderEffect> _effects = new(StringComparer.Ordinal);

    /// <summary>Gets the registered effect names.</summary>
    public IReadOnlyCollection<string> Names => _effects.Keys;

    /// <summary>
    /// Creates a library with the built-in glow and shimmer effects compiled.
    /// </summary>
    /// <returns>The library.</returns>
    public static FxShaderLibrary CreateDefault()
    {
        var library = new FxShaderLibrary();
        library.Register(BuiltInShaders.CreateGlow());
        library.Register(BuiltInShaders.CreateShimmer());
        return library;
    }

    /// <summary>
    /// Registers an effect, replacing (and disposing) any effect with the same name.
    /// </summary>
    /// <param name="effect">The effect; the library takes ownership.</param>
    public void Register(IFxShaderEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (_effects.TryGetValue(effect.Name, out IFxShaderEffect? replaced) && !ReferenceEquals(replaced, effect))
        {
            replaced.Dispose();
        }

        _effects[effect.Name] = effect;
    }

    /// <summary>
    /// Looks up an effect.
    /// </summary>
    /// <param name="name">The effect name.</param>
    /// <param name="effect">The effect when found.</param>
    /// <returns><see langword="true"/> when the effect is registered.</returns>
    public bool TryGet(string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IFxShaderEffect? effect) =>
        _effects.TryGetValue(name, out effect);

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (IFxShaderEffect effect in _effects.Values)
        {
            effect.Dispose();
        }

        _effects.Clear();
    }
}
