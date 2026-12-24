// <copyright file="ConsumableTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The targeted consumables (Wild, Swap, Hammer and Lightning Rod): how many tiles each takes and which tiles it can
/// take on the board now. The screen lights the candidates and the player picks among them; the picks are checked again
/// as the consumable is used, since play goes on while the player picks.
/// </summary>
public static class ConsumableTarget
{
    /// <summary>
    /// Gets how many tiles a consumable takes: the fewest and the most; (0, 0) for one that takes none.
    /// </summary>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns>The fewest and the most picks.</returns>
    public static (int Fewest, int Most) PicksOf(ConsumableKind kind) => kind switch
    {
        ConsumableKind.Wild => (1, 1),
        ConsumableKind.Swap => (2, 2),
        ConsumableKind.Hammer => (1, 1),
        ConsumableKind.LightningRod => (2, 4),
        _ => (0, 0),
    };

    /// <summary>
    /// Gets a value indicating whether a consumable is targeted: the player picks its tiles.
    /// </summary>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns><see langword="true"/> for Wild, Swap, Hammer and Lightning Rod.</returns>
    public static bool IsTargeted(ConsumableKind kind) => PicksOf(kind).Most > 0;

    /// <summary>
    /// Gets the squares a targeted consumable can take on the board now, in reading order: a plain tile above the water
    /// for Wild and Lightning Rod, any tile above the water for Swap, and an Ash or frozen tile for Hammer. None while
    /// the session is over, nor for a Lightning Rod while another waits for its storm.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns>The squares.</returns>
    public static IReadOnlyList<TilePosition> Candidates(ArcadeSession session, ConsumableKind kind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArcadeBoard board = session.Board;
        if (session.IsOver || (kind == ConsumableKind.LightningRod && session.LightningRod is not null))
        {
            return [];
        }

        Func<TilePosition, bool> takes = kind switch
        {
            ConsumableKind.Wild or ConsumableKind.LightningRod => square => !board.IsSubmerged(square) && TileFaces.IsPlain(board.TileAt(square)),
            ConsumableKind.Swap => square => !board.IsSubmerged(square),
            ConsumableKind.Hammer => square => board.TileAt(square) is var tile && (tile.Has(AshModifier.ModifierId) || tile.Has(FrozenModifier.ModifierId) || tile.Has("stone")),
            _ => _ => false,
        };
        return [.. board.Positions.Where(takes)];
    }
}
