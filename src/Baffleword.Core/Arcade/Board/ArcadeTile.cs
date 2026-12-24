// <copyright file="ArcadeTile.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One tile of an arcade board: the die it is (an index into the board's dice set), the face that die shows, and an
/// optional <see cref="TileModifier"/> with its state. Tiles are immutable; the board replaces a tile to change it.
/// </summary>
/// <remarks>
/// <see cref="Id"/> follows the tile as cascades move it down the board, so a screen can animate the same tile from one
/// square to another. A new tile that drops in gets a new id.
/// </remarks>
public sealed record ArcadeTile
{
    /// <summary>Gets the tile's id: unique within a session, kept while the tile moves.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the index of the tile's die in the board's dice set (<see cref="ArcadeBoard.Dice"/>).</summary>
    public required int Die { get; init; }

    /// <summary>Gets the face the die shows, upper case, such as <c>A</c> or <c>QU</c>.</summary>
    public required string Face { get; init; }

    /// <summary>Gets the tile's modifier, or <see langword="null"/> for a plain tile.</summary>
    public TileModifier? Modifier { get; init; }

    /// <summary>Gets the modifier's state on this tile; default for a plain tile.</summary>
    public ModifierState ModifierState { get; init; }

    /// <summary>Gets a value indicating whether the tile can be traced: plain tiles always can.</summary>
    public bool IsSelectable => Modifier is null || !Modifier.BlocksSelection(ModifierState);

    /// <summary>Gets a value indicating whether the tile counts as any letter (<see cref="LetterRule.AnyLetter"/>).</summary>
    public bool IsWildcard => Modifier?.LetterRule == LetterRule.AnyLetter;

    /// <summary>Gets a value indicating whether this hazard may be opened when it seals the last word.</summary>
    internal bool CanOpenForRoute => Modifier?.Id is "frozen" or "vine" or "ash" or "buried-sand" or "glitch" or "stone" or "thorn-vine" or "tentacle";

    /// <summary>
    /// Gets a value indicating whether the tile carries a given modifier.
    /// </summary>
    /// <param name="modifierId">The modifier's id.</param>
    /// <returns><see langword="true"/> when the tile's modifier has that id.</returns>
    public bool Has(string modifierId) => string.Equals(Modifier?.Id, modifierId, StringComparison.Ordinal);
}
