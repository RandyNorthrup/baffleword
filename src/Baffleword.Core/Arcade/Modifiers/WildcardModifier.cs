// <copyright file="WildcardModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Wildcard: the tile counts as any one letter. When a word is traced through it, the
/// word resolver picks the letter that makes the best valid word not found yet, and the result says which letter it
/// became so the board can show it. It bursts like any used tile.
/// </summary>
public sealed class WildcardModifier : TileModifier
{
    /// <summary>The Wildcard's id.</summary>
    public const string ModifierId = "wildcard";

    /// <summary>
    /// Initializes a new instance of the <see cref="WildcardModifier"/> class.
    /// </summary>
    public WildcardModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override LetterRule LetterRule => LetterRule.AnyLetter;
}
