// <copyright file="FrozenModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Frozen tile: ice of one to <see cref="TileTuning.MaximumIceLayers"/> layers (its
/// <see cref="ModifierState.Charges"/>) that can't be traced. Each valid word that uses a tile next to it takes one
/// layer off; the last layer shatters and frees the tile, its letter as it was. Torch melts every frozen tile at once.
/// </summary>
public sealed class FrozenModifier : TileModifier
{
    /// <summary>The Frozen tile's id.</summary>
    public const string ModifierId = "frozen";

    /// <summary>
    /// Initializes a new instance of the <see cref="FrozenModifier"/> class.
    /// </summary>
    public FrozenModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <summary>Gets one layer of ice, unless a spawn table gives more.</summary>
    public override ModifierState InitialState => new(1, TimeSpan.Zero);

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ModifierState state = context.Tile.ModifierState;
        return state.Charges > 1
            ? [new SetModifierStateEffect(context.Position, state with { Charges = state.Charges - 1 })]
            : [new ClearModifierEffect(context.Position)];
    }
}
