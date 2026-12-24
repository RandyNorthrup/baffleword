// <copyright file="IHintService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Hints;

using Baffleword.Core.Models;

/// <summary>
/// Gives hints in rounds whose setup allows them (Casual and Custom, never Tournament).
/// </summary>
public interface IHintService
{
    /// <summary>
    /// Starts hinting for a round. The round's board must be solved (<see cref="GameRound.AllPossibleWords"/>), which
    /// the game engine does when a round with hints starts.
    /// </summary>
    /// <param name="round">The round being played.</param>
    /// <returns>The round's hints; deterministic for the round's board and the order of the player's requests.</returns>
    /// <exception cref="ArgumentException">The round's setup does not allow hints.</exception>
    HintSession Start(GameRound round);
}
