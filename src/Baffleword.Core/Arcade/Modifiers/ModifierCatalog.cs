// <copyright file="ModifierCatalog.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Collections.Frozen;

/// <summary>
/// The tile modifiers a build knows, by id. Level spawn tables (<see cref="ModifierSpawn"/>) and
/// <see cref="PlaceModifierEffect"/> name modifiers by id; the catalog turns the id into the rules.
/// </summary>
public sealed class ModifierCatalog
{
    private readonly FrozenDictionary<string, TileModifier> _byId;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModifierCatalog"/> class.
    /// </summary>
    /// <param name="modifiers">The modifiers; ids must be unique.</param>
    /// <exception cref="ArgumentException">Two modifiers share an id.</exception>
    public ModifierCatalog(IEnumerable<TileModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        TileModifier[] all = [.. modifiers];
        string? duplicate = all.GroupBy(modifier => modifier.Id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicate is not null)
        {
            throw new ArgumentException($"Two tile modifiers share the id '{duplicate}'.", nameof(modifiers));
        }

        All = all;
        _byId = all.ToFrozenDictionary(modifier => modifier.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the modifiers this build ships: the <see cref="GoldModifier"/> and <see cref="WildcardModifier"/>, and M7's
    /// <see cref="ClockModifier"/>, <see cref="CoinModifier"/>, <see cref="GemModifier"/>, <see cref="FrozenModifier"/> and
    /// <see cref="VineModifier"/>.
    /// </summary>
    public static ModifierCatalog Default { get; } = new(
        [
            new GoldModifier(), new WildcardModifier(), new ClockModifier(), new CoinModifier(), new GemModifier(), new FrozenModifier(), new VineModifier(),
            new BombModifier(), new LavaModifier(), new BurningModifier(), new AshModifier(), new FireOpalModifier(), new PearlModifier(),
            new LightningModifier(), new StunnedModifier(), new SpinnerModifier(), new FadingModifier(), new LockedModifier(),
            new HoleModifier(), new FlamingModifier(),
            .. CampaignTile.All,
            .. AdventureTile.All,
        ]);

    /// <summary>Gets every modifier, in the order given.</summary>
    public IReadOnlyList<TileModifier> All { get; }

    /// <summary>
    /// Finds a modifier by id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="modifier">The modifier, when found.</param>
    /// <returns><see langword="true"/> when the catalog has the id.</returns>
    public bool TryGet(string? id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TileModifier? modifier)
    {
        if (id is not null && _byId.TryGetValue(id, out TileModifier? found))
        {
            modifier = found;
            return true;
        }

        modifier = null;
        return false;
    }

    /// <summary>
    /// Gets a modifier by id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The modifier.</returns>
    /// <exception cref="KeyNotFoundException">The catalog has no modifier with that id.</exception>
    public TileModifier Get(string id) =>
        TryGet(id, out TileModifier? modifier) ? modifier : throw new KeyNotFoundException($"No tile modifier has the id '{id}'.");
}
