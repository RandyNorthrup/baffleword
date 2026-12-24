// <copyright file="IGameEngine.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// Orchestrates the Baffleword game round lifecycle.
/// </summary>
public interface IGameEngine
{
    /// <summary>
    /// Gets the current game round, or <see langword="null"/> if no round is active.
    /// </summary>
    GameRound? CurrentRound { get; }

    /// <summary>
    /// Starts a new game round with a setup. A setup with a <see cref="GameSetup.BoardSeed"/> plays the board that
    /// seed identifies (<see cref="IBoardGenerator.Generate(GameMode, Random.BoardSeed)"/>); otherwise the engine draws
    /// a fresh seed and plays its board, so every round has a <see cref="GameRound.BoardSeed"/> to share. Untimed
    /// setups (Casual, or Custom with no timer) run until <see cref="EndRound"/> is called. Casual, Daily and hinted
    /// rounds have their board solved at once, so <see cref="GameRound.AllPossibleWords"/> is known while they are
    /// played.
    /// </summary>
    /// <param name="setup">The setup: board, play style, variants, seed, timer, minimum word length and hints.</param>
    /// <returns>The newly created game round, whose <see cref="GameRound.Setup"/> is <paramref name="setup"/>.</returns>
    GameRound StartRound(GameSetup setup);

    /// <summary>
    /// Starts a new game round from rules alone: the same as <see cref="StartRound(GameSetup)"/> with
    /// <see cref="GameSetup.ForRules"/>, so a board's official rules start a Tournament round.
    /// </summary>
    /// <param name="timerDuration">The timer duration for the round.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <param name="mode">The game mode.</param>
    /// <returns>The newly created game round.</returns>
    GameRound StartRound(TimeSpan timerDuration, int minimumWordLength, GameMode mode = GameMode.Standard);

    /// <summary>
    /// Submits a word for validation in the current round.
    /// </summary>
    /// <param name="word">The word to submit.</param>
    /// <returns>The validation result.</returns>
    WordResult SubmitWord(string word);

    /// <summary>
    /// Ends the current round and solves the board (unless it was solved when the round started). This is also how a
    /// player finishes an untimed round.
    /// </summary>
    /// <returns>The completed game round with solve results.</returns>
    GameRound EndRound();

    /// <summary>
    /// Pauses the current round.
    /// </summary>
    void PauseRound();

    /// <summary>
    /// Resumes the current round.
    /// </summary>
    void ResumeRound();
}
