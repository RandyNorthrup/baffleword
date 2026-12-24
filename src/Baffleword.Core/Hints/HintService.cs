// <copyright file="HintService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Hints;

using Baffleword.Core.Models;

/// <summary>
/// The game's <see cref="IHintService"/>. Each round's hints draw from a <see cref="Random.SeededRandomSource"/>
/// seeded by <see cref="SeedFor"/>: the round's board seed when it has one, otherwise a stable hash of the board's
/// letters. The same board and the same requests always give the same hints, on every platform.
/// </summary>
public sealed class HintService : IHintService
{
    private const ulong FnvOffsetBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;
    private const char CellSeparator = '|';

    /// <summary>
    /// Gets the seed a round's hints are drawn with: its board seed's value when the round has one, otherwise the
    /// 64-bit FNV-1a hash of the board's letters in row-major order (a blocked tile hashes as "#").
    /// </summary>
    /// <param name="round">The round.</param>
    /// <returns>The seed.</returns>
    public static ulong SeedFor(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        if (round.Setup.BoardSeed is { } seed)
        {
            return seed.Value;
        }

        ulong hash = FnvOffsetBasis;
        foreach (BoardCell cell in round.Board.AllCells)
        {
            foreach (char letter in cell.IsBlocked ? "#" : cell.Letter)
            {
                hash = Mix(hash, letter);
            }

            hash = Mix(hash, CellSeparator);
        }

        return hash;
    }

    /// <inheritdoc/>
    public HintSession Start(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return new HintSession(round, SeedFor(round));
    }

    private static ulong Mix(ulong hash, char value) => unchecked((hash ^ value) * FnvPrime);
}
