// <copyright file="ArcadeBoardFactory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// Deals the opening arcade board of a seed: exactly the classic board <see cref="Services.BoardGenerator"/> deals for
/// that seed (the same shuffle of the dice and the same rolls, in the same order), with each tile remembering its die so
/// a cascade can roll it again.
/// </summary>
public static class ArcadeBoardFactory
{
    /// <summary>
    /// Deals a board.
    /// </summary>
    /// <param name="mode">The board: its size and dice.</param>
    /// <param name="seed">The seed.</param>
    /// <param name="firstTileId">The id the first tile gets; the others follow in row-major order.</param>
    /// <returns>The board, with no modifiers.</returns>
    public static ArcadeBoard Deal(GameMode mode, BoardSeed seed, int firstTileId = 0)
    {
        GameModeConfig config = GameModeConfig.ForMode(mode);
        SeededRandomSource random = SeededRandomSource.FromSeed(seed.Value);

        // The same Fisher-Yates deal BoardGenerator makes on the dice themselves: shuffling the dice's indices takes the
        // same draws and gives the same order.
        int[] order = [.. Enumerable.Range(0, config.Dice.Count)];
        random.Shuffle(order.AsSpan());
        var tiles = new ArcadeTile[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            tiles[i] = new ArcadeTile { Id = firstTileId + i, Die = order[i], Face = config.Dice[order[i]].Roll(random) };
        }

        return new ArcadeBoard(mode, tiles);
    }
}
