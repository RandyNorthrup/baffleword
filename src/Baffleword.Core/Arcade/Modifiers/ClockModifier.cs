// <copyright file="ClockModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Clock tile: a word traced through it adds time to the clock
/// (<see cref="TileTuning.ClockTime"/>; Endless keeps its maximum). It reads as its own face and bursts like any used tile.
/// </summary>
public sealed class ClockModifier : TileModifier
{
    /// <summary>The Clock tile's id.</summary>
    public const string ModifierId = "clock";

    /// <summary>
    /// Initializes a new instance of the <see cref="ClockModifier"/> class.
    /// </summary>
    public ClockModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new TimeChangeEffect(context.Tuning.Tiles.ClockTime)];
    }
}
