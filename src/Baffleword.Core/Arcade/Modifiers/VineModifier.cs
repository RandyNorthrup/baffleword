// <copyright file="VineModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Overgrown tile: vines that can't be traced. Every
/// <see cref="TileTuning.VineSpreadInterval"/> they spread to a plain neighbor, drawn on the session's spread stream, while
/// the board holds fewer vines than <see cref="TileTuning.VineMaximumShare"/> of its tiles. A valid word that uses a tile
/// next to it cuts it back to a plain tile; Shears cut every vine at once.
/// </summary>
public sealed class VineModifier : TileModifier
{
    /// <summary>The Overgrown tile's id.</summary>
    public const string ModifierId = "vine";

    /// <summary>
    /// Initializes a new instance of the <see cref="VineModifier"/> class.
    /// </summary>
    public VineModifier()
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
        if (state.Elapsed < tiles.VineSpreadInterval)
        {
            return [];
        }

        // The spread's clock restarts either way, so a vine with nowhere to go tries again an interval later.
        var restart = new SetModifierStateEffect(context.Position, state with { Elapsed = state.Elapsed - tiles.VineSpreadInterval });
        ArcadeBoard board = context.Board;
        int cap = (int)Math.Floor(tiles.VineMaximumShare * board.Tiles.Count);
        TilePosition[] plain = [.. board.NeighborsOf(context.Position).Where(square => IsPlain(board.TileAt(square)))];
        if (plain.Length == 0 || board.Count(ModifierId) >= cap)
        {
            return [restart];
        }

        int pick = Math.Min(plain.Length - 1, (int)(context.Random.NextDouble() * plain.Length));
        return [new PlaceModifierEffect(plain[pick], ModifierId), restart];
    }

    private static bool IsPlain(ArcadeTile tile) => tile.Modifier is null && tile.Face.Length > 0;
}
