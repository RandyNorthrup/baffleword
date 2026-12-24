// <copyright file="FxPresetLibrary.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// The registered presets, in registration order. Warm-up renders every registered preset once.
/// Register presets before the engine starts rendering; lookups never allocate.
/// </summary>
public sealed class FxPresetLibrary
{
    private readonly Dictionary<string, FxEffectPreset> _byId = new(StringComparer.Ordinal);
    private ImmutableArray<FxEffectPreset> _all = [];

    /// <summary>Gets every registered preset in registration order.</summary>
    public ImmutableArray<FxEffectPreset> All => _all;

    /// <summary>
    /// Registers a preset, replacing any preset with the same identifier in place.
    /// </summary>
    /// <param name="preset">The preset.</param>
    public void Register(FxEffectPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (_byId.TryGetValue(preset.Id, out FxEffectPreset? existing))
        {
            _all = _all.Replace(existing, preset);
        }
        else
        {
            _all = _all.Add(preset);
        }

        _byId[preset.Id] = preset;
    }

    /// <summary>
    /// Looks up a preset.
    /// </summary>
    /// <param name="id">The preset identifier.</param>
    /// <param name="preset">The preset when found.</param>
    /// <returns><see langword="true"/> when the preset is registered.</returns>
    public bool TryGet(string id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FxEffectPreset? preset) =>
        _byId.TryGetValue(id, out preset);
}
