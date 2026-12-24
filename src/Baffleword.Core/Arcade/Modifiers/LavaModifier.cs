// <copyright file="LavaModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Lava: it can't be traced, and every <see cref="TileTuning.LavaBurnInterval"/> it sets a random
/// plain neighbor burning (<see cref="BurningModifier"/>), which turns to Ash. A valid word next to it cools it to a
/// plain tile.
/// </summary>
public sealed class LavaModifier : TileModifier
{
    /// <summary>Lava's id in catalogs and spawn tables.</summary>
    public const string ModifierId = "lava";

    /// <summary>
    /// Initializes a new instance of the <see cref="LavaModifier"/> class.
    /// </summary>
    public LavaModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new ClearModifierEffect(context.Position)];
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        ModifierState state = context.Tile.ModifierState;
        if (state.Elapsed < tiles.LavaBurnInterval)
        {
            return [];
        }

        // The burn's clock restarts either way, so lava with nothing to burn tries again an interval later.
        var restart = new SetModifierStateEffect(context.Position, state with { Elapsed = state.Elapsed - tiles.LavaBurnInterval });
        ArcadeBoard board = context.Board;
        TilePosition[] plain = [.. board.NeighborsOf(context.Position).Where(square => TileFaces.IsPlain(board.TileAt(square)))];
        if (plain.Length == 0)
        {
            return [restart];
        }

        return [new PlaceModifierEffect(plain[context.Random.NextInt(plain.Length)], BurningModifier.ModifierId), restart];
    }
}
