// <copyright file="StunnedModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile a discharging lightning tile stunned: it can't be traced for <see cref="TileTuning.StunTime"/>, then is plain
/// again.
/// </summary>
public sealed class StunnedModifier : TileModifier
{
    /// <summary>The stunned tile's id.</summary>
    public const string ModifierId = "stunned";

    /// <summary>
    /// Initializes a new instance of the <see cref="StunnedModifier"/> class.
    /// </summary>
    public StunnedModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Tile.ModifierState.Elapsed < context.Tuning.Tiles.StunTime ? [] : [new ClearModifierEffect(context.Position)];
    }
}
