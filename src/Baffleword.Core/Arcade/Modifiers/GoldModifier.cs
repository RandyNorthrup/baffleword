// <copyright file="GoldModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Gold tile: a word traced through it scores double. Two Gold tiles in one word make it
/// ×4. It reads as its own face and bursts like any used tile.
/// </summary>
public sealed class GoldModifier : TileModifier
{
    /// <summary>The Gold tile's id.</summary>
    public const string ModifierId = "gold";

    /// <summary>The factor a word through a Gold tile is multiplied by.</summary>
    public const int Multiplier = 2;

    /// <summary>
    /// Initializes a new instance of the <see cref="GoldModifier"/> class.
    /// </summary>
    public GoldModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override int WordMultiplier => Multiplier;
}
