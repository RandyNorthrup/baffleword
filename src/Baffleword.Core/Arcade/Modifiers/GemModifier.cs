// <copyright file="GemModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Gem tile: a word traced through it charges a random consumable, one more in the bank
/// (<see cref="ChargeConsumableEffect"/>, drawn on the session's spread stream so the same seed and moves give the same
/// gem); when every stack is full it gives coins instead (<see cref="TileTuning.GemFullBankCoins"/>). It reads as its own
/// face and bursts like any used tile.
/// </summary>
public sealed class GemModifier : TileModifier
{
    /// <summary>The Gem tile's id.</summary>
    public const string ModifierId = "gem";

    /// <summary>
    /// Initializes a new instance of the <see cref="GemModifier"/> class.
    /// </summary>
    public GemModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new ChargeConsumableEffect(context.Random.NextDouble())];
    }
}
