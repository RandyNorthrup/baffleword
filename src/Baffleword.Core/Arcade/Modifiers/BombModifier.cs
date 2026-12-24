// <copyright file="BombModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A bomb: its fuse counts down <see cref="TileTuning.BombFuse"/> on its tile. Used in a valid word
/// in time it is defused, and its plain neighbors burst with the word for <see cref="TileTuning.BombDefusePoints"/>
/// points. When the fuse runs out it explodes: the clock loses <see cref="TileTuning.BombPenalty"/>, the bomb's tile and
/// its neighbors turn to other faces of their dice, and a bomb in the blast goes off
/// <see cref="TileTuning.BombChainDelay"/> later. Its state's charges hold its place in a chain of explosions.
/// </summary>
public sealed class BombModifier : TileModifier
{
    /// <summary>The bomb's id in catalogs and spawn tables.</summary>
    public const string ModifierId = "bomb";

    /// <summary>
    /// Initializes a new instance of the <see cref="BombModifier"/> class.
    /// </summary>
    public BombModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <summary>
    /// Gets the time left on a bomb's fuse.
    /// </summary>
    /// <param name="state">The bomb's state.</param>
    /// <param name="tiles">The tiles' tuning.</param>
    /// <returns>The time left, never below zero.</returns>
    public static TimeSpan FuseLeft(ModifierState state, TileTuning tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        TimeSpan left = tiles.BombFuse - state.Elapsed;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    /// <summary>
    /// Gets a value indicating whether a bomb's fuse is in its last part (<see cref="TileTuning.BombFastFuse"/>), which
    /// burns visibly faster.
    /// </summary>
    /// <param name="state">The bomb's state.</param>
    /// <param name="tiles">The tiles' tuning.</param>
    /// <returns><see langword="true"/> when the fuse runs short.</returns>
    public static bool IsFuseShort(ModifierState state, TileTuning tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return FuseLeft(state, tiles) <= tiles.BombFastFuse;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        TimeSpan left = FuseLeft(context.Tile.ModifierState, tiles);
        if (left <= TimeSpan.Zero)
        {
            return [];
        }

        var onPath = new HashSet<TilePosition>(context.Path);
        List<ModifierEffect> effects = [new BombDefusedEffect(context.Position, left < tiles.BombCloseCall), new ScoreBonusEffect(tiles.BombDefusePoints)];
        effects.AddRange(context.Board.NeighborsOf(context.Position)
            .Where(square => !onPath.Contains(square) && TileFaces.IsPlain(context.Board.TileAt(square)))
            .Select(square => new BurstEffect(square)));
        return effects;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        if (FuseLeft(context.Tile.ModifierState, tiles) > TimeSpan.Zero)
        {
            return [];
        }

        ArcadeBoard board = context.Board;
        int chain = Math.Max(1, context.Tile.ModifierState.Charges);
        List<ModifierEffect> effects =
        [
            new BombExplodedEffect(context.Position, chain),
            new TimeChangeEffect(-tiles.BombPenalty),
            new ClearModifierEffect(context.Position),
        ];
        if (TileFaces.Other(board, context.Tile, context.Random) is { } own)
        {
            effects.Add(new ChangeFaceEffect(context.Position, own));
        }

        foreach (TilePosition square in board.NeighborsOf(context.Position))
        {
            ArcadeTile neighbor = board.TileAt(square);
            if (neighbor.Has(ModifierId))
            {
                // A bomb in the blast goes off a moment later, one further along the chain, unless its fuse is shorter.
                TimeSpan elapsedSoon = tiles.BombFuse - tiles.BombChainDelay;
                if (neighbor.ModifierState.Elapsed < elapsedSoon)
                {
                    effects.Add(new SetModifierStateEffect(square, new ModifierState(chain + 1, elapsedSoon)));
                }
            }
            else if (!neighbor.IsWildcard && TileFaces.Other(board, neighbor, context.Random) is { } face)
            {
                effects.Add(new ChangeFaceEffect(square, face));
            }
        }

        return effects;
    }
}
