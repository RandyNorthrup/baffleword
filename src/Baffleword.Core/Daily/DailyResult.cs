// <copyright file="DailyResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// One Daily attempt: the board of a date and how the player did. There is at most one per date and board, written
/// when the attempt is spent and updated as it is played, so the Daily records are a ranked table keyed by date and
/// board (ready to upload to a Daily leaderboard later).
/// </summary>
/// <param name="Date">The Daily's date: the player's local calendar date its board belongs to.</param>
/// <param name="Board">The board.</param>
/// <param name="Seed">The board's seed (<see cref="DailySeed"/>).</param>
/// <param name="Outcome">Whether the attempt is being played, completed or quit.</param>
/// <param name="Score">The score so far, or the final score.</param>
/// <param name="WordsFound">The valid words found.</param>
/// <param name="TotalWords">The words on the board.</param>
/// <param name="LongestWord">The longest word found, or an empty string.</param>
/// <param name="StartedAtUtc">When the attempt was spent (the round started), in UTC.</param>
/// <param name="FinishedAtUtc">When the round ended, in UTC; <see langword="null"/> while it is being played.</param>
public sealed record DailyResult(
    DateOnly Date,
    GameMode Board,
    BoardSeed Seed,
    DailyOutcome Outcome,
    int Score,
    int WordsFound,
    int TotalWords,
    string LongestWord,
    DateTime StartedAtUtc,
    DateTime? FinishedAtUtc)
{
    /// <summary>
    /// Gets the share of the board's words found, from 0 to 100.
    /// </summary>
    public double CompletionPercentage => TotalWords > 0 ? (double)WordsFound / TotalWords * 100.0 : 0.0;

    /// <summary>
    /// Gets the number of letters in the longest word found; 0 when none was found.
    /// </summary>
    public int LongestWordLength => LongestWord.Length;

    /// <summary>
    /// Gets the board's code, to replay it (<see cref="BoardCode"/>).
    /// </summary>
    public BoardCode Code => new(Board, Seed);

    /// <summary>
    /// Describes a Daily attempt at the moment it is spent, before anything is found.
    /// </summary>
    /// <param name="setup">The Daily setup.</param>
    /// <param name="startedAtUtc">The moment the attempt is spent, in UTC.</param>
    /// <returns>A started attempt with no score.</returns>
    /// <exception cref="ArgumentException">The setup is not a Daily.</exception>
    public static DailyResult Started(Setup.GameSetup setup, DateTime startedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.DailyDate is not { } date || setup.BoardSeed is not { } seed)
        {
            throw new ArgumentException($"Only a Daily setup has a Daily attempt, not a {setup.PlayStyleKey} setup.", nameof(setup));
        }

        return new DailyResult(date, setup.Board, seed, DailyOutcome.Started, 0, 0, 0, string.Empty, startedAtUtc, null);
    }

    /// <summary>
    /// Describes a Daily round as it stands.
    /// </summary>
    /// <param name="round">The round; its setup must be a Daily.</param>
    /// <param name="outcome">How the attempt stands.</param>
    /// <param name="finishedAtUtc">When the round ended, or <see langword="null"/> while it is being played.</param>
    /// <returns>The attempt's record.</returns>
    /// <exception cref="ArgumentException">The round is not a Daily.</exception>
    public static DailyResult From(GameRound round, DailyOutcome outcome, DateTime? finishedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(round);
        if (round.Setup.DailyDate is not { } date || round.Setup.BoardSeed is not { } seed)
        {
            throw new ArgumentException($"Only a Daily round has a Daily record, not a {round.Setup.PlayStyleKey} round.", nameof(round));
        }

        string longest = round.SubmittedWords
            .Where(word => word.Status == WordStatus.Valid)
            .OrderByDescending(word => word.Word.Length)
            .Select(word => word.Word)
            .FirstOrDefault() ?? string.Empty;
        return new DailyResult(
            date,
            round.Mode,
            seed,
            outcome,
            round.Score,
            round.ValidWordCount,
            round.TotalPossibleWords,
            longest,
            round.StartedAt,
            finishedAtUtc);
    }
}
