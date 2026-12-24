// <copyright file="IBoardGenerator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// Generates Baffleword game boards.
/// </summary>
public interface IBoardGenerator
{
    /// <summary>
    /// Generates a new randomized game board for the specified game mode.
    /// </summary>
    /// <param name="mode">The game mode determining board size and dice.</param>
    /// <returns>A new <see cref="GameBoard"/> with randomly rolled dice.</returns>
    GameBoard Generate(GameMode mode = GameMode.Standard);

    /// <summary>
    /// Generates the board that <paramref name="seed"/> identifies for the specified game mode.
    /// </summary>
    /// <remarks>
    /// The result depends only on <paramref name="mode"/> and <paramref name="seed"/>: the same pair always gives the
    /// identical board, on every OS, architecture and .NET version, whatever random source the generator was
    /// created with.
    /// </remarks>
    /// <param name="mode">The game mode determining board size and dice.</param>
    /// <param name="seed">The seed that identifies the board.</param>
    /// <returns>The board for <paramref name="mode"/> and <paramref name="seed"/>.</returns>
    GameBoard Generate(GameMode mode, BoardSeed seed);
}
