// <copyright file="TileModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The rules of one kind of special tile: a bonus or a hazard that sits on a board tile and
/// changes how the tile is selected, read and scored, and what happens when it, or a tile next to it, is used, or as
/// play time passes. One instance serves every tile of its kind; the per-tile data lives in the tile's
/// <see cref="ModifierState"/>.
/// </summary>
/// <remarks>
/// <para>
/// Every member has a neutral default, so a modifier overrides only the hooks it needs. The session calls the hooks in a
/// fixed order (see <see cref="ArcadeSession"/>): the used tiles' <see cref="OnUsed"/> in path order, then the
/// neighbors' <see cref="OnNeighborUsed"/> in board order, then the cascade; and on every tick each modifier's
/// <see cref="OnTick"/> in board order. Hooks return <see cref="ModifierEffect"/>s, which the session applies in the
/// order returned.
/// </para>
/// <para>
/// M6 ships the framework with two bonus tiles, <see cref="GoldModifier"/> (word ×2) and <see cref="WildcardModifier"/>
/// (any letter). The M7 catalog fills in the rest: Clock and Coin use <see cref="OnUsed"/>; Frozen and Overgrown use
/// <see cref="BlocksSelection"/> and <see cref="OnNeighborUsed"/>; Overgrown, Bomb and Spinner use <see cref="OnTick"/>;
/// Chained and the Piñata use <see cref="StaysWhenUsed"/>.
/// </para>
/// </remarks>
public abstract class TileModifier
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TileModifier"/> class.
    /// </summary>
    /// <param name="id">The stable id, lower case, such as <c>gold</c>; level spawn tables name modifiers by it.</param>
    /// <param name="kind">Whether the modifier is a bonus or a hazard.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is empty.</exception>
    protected TileModifier(string id, ModifierKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Kind = kind;
    }

    /// <summary>Gets the stable id, such as <c>gold</c>.</summary>
    public string Id { get; }

    /// <summary>Gets whether the modifier is a bonus or a hazard.</summary>
    public ModifierKind Kind { get; }

    /// <summary>Gets how the tile's letters count in a word; <see cref="LetterRule.Face"/> unless overridden.</summary>
    public virtual LetterRule LetterRule => LetterRule.Face;

    /// <summary>
    /// Gets the factor a word through this tile is multiplied by; 1 unless overridden. Several modifiers in one word
    /// multiply together.
    /// </summary>
    public virtual int WordMultiplier => 1;

    /// <summary>Gets the state a newly placed modifier starts with; zero charges unless overridden.</summary>
    public virtual ModifierState InitialState => default;

    /// <summary>Gets the word multiplier for a tile's current state.</summary>
    /// <param name="state">The tile's state on the board.</param>
    /// <returns>The score multiplier.</returns>
    public virtual int MultiplierFor(ModifierState state) => WordMultiplier;

    /// <summary>
    /// Gets a value indicating whether the tile can't be traced in its current state (ice, vines, ash).
    /// </summary>
    /// <param name="state">The tile's modifier state.</param>
    /// <returns><see langword="false"/> unless overridden.</returns>
    public virtual bool BlocksSelection(ModifierState state) => false;

    /// <summary>
    /// Gets a value indicating whether a tile used in a valid word stays on the board instead of bursting (a Chained
    /// tile's first use, a Piñata's first two hits). Its <see cref="OnUsed"/> still runs.
    /// </summary>
    /// <param name="state">The tile's modifier state when the word is found.</param>
    /// <returns><see langword="false"/> unless overridden: used tiles burst.</returns>
    public virtual bool StaysWhenUsed(ModifierState state) => false;

    /// <summary>
    /// Called when the tile is part of a valid word, before the word's tiles burst.
    /// </summary>
    /// <param name="context">The board, the tile and the word.</param>
    /// <returns>The effects to apply; none unless overridden.</returns>
    public virtual IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context) => [];

    /// <summary>
    /// Called when a valid word uses a tile next to this one (and not this one), before the word's tiles burst.
    /// </summary>
    /// <param name="context">The board, the tile and the word.</param>
    /// <returns>The effects to apply; none unless overridden.</returns>
    public virtual IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context) => [];

    /// <summary>
    /// Called as play time passes, after the tile's <see cref="ModifierState.Elapsed"/> has grown by
    /// <paramref name="elapsed"/>.
    /// </summary>
    /// <param name="context">The board and the tile; no word.</param>
    /// <param name="elapsed">The play time since the previous tick.</param>
    /// <returns>The effects to apply; none unless overridden.</returns>
    public virtual IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed) => [];

    /// <inheritdoc/>
    public override string ToString() => Id;
}
