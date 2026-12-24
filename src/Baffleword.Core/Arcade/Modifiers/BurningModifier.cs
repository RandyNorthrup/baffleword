// <copyright file="BurningModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile lava set burning: it can't be traced, and after <see cref="TileTuning.BurnTime"/> it
/// turns to Ash.
/// </summary>
public sealed class BurningModifier : TileModifier
{
    /// <summary>The burning tile's id.</summary>
    public const string ModifierId = "burning";

    /// <summary>
    /// Initializes a new instance of the <see cref="BurningModifier"/> class.
    /// </summary>
    public BurningModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Tile.ModifierState.Elapsed < context.Tuning.Tiles.BurnTime
            ? []
            : [new ClearModifierEffect(context.Position), new PlaceModifierEffect(context.Position, AshModifier.ModifierId)];
    }
}
