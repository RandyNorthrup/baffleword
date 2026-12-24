// <copyright file="ArcadeRunRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// One finished arcade run, as saved: a Level Run (its world, the levels cleared and the level it ended on) or an
/// Endless run (its survival time). It keeps what the run-wide achievements are judged on (the Fevers started and the
/// letters used), so they can be counted from saved runs too.
/// </summary>
public sealed record ArcadeRunRecord
{
    /// <summary>Gets the mode.</summary>
    public required ArcadeMode Mode { get; init; }

    /// <summary>Gets the world of a Level Run; <see langword="null"/> for Endless.</summary>
    public string? WorldId { get; init; }

    /// <summary>Gets the run's seed, which replays its boards.</summary>
    public required BoardSeed Seed { get; init; }

    /// <summary>Gets how the run ended.</summary>
    public required ArcadeRunOutcome Outcome { get; init; }

    /// <summary>Gets the run's score.</summary>
    public required int Score { get; init; }

    /// <summary>Gets the levels a Level Run cleared; 0 for Endless.</summary>
    public int LevelsCleared { get; init; }

    /// <summary>Gets the level a Level Run ended on; 0 for Endless.</summary>
    public int LastLevel { get; init; }

    /// <summary>Gets the words found over the whole run.</summary>
    public int WordsFound { get; init; }

    /// <summary>Gets the run's longest word, or an empty string.</summary>
    public string LongestWord { get; init; } = string.Empty;

    /// <summary>Gets the highest combo multiplier reached, in hundredths.</summary>
    public int BestComboHundredths { get; init; } = ArcadeLevelResult.NoCombo;

    /// <summary>Gets how many Fevers started over the whole run.</summary>
    public int Fevers { get; init; }

    /// <summary>Gets the letters the run's words used (<see cref="ArcadeLetters"/>).</summary>
    public string LettersUsed { get; init; } = string.Empty;

    /// <summary>Gets the run's play time: an Endless run's survival time.</summary>
    public TimeSpan PlayTime { get; init; }

    /// <summary>Gets when the run started, in UTC.</summary>
    public required DateTime StartedAtUtc { get; init; }

    /// <summary>Gets when the run ended, in UTC.</summary>
    public required DateTime FinishedAtUtc { get; init; }

    /// <summary>
    /// Gets the record of a finished Endless run.
    /// </summary>
    /// <param name="session">The Endless session, over.</param>
    /// <param name="startedAtUtc">When it started, in UTC.</param>
    /// <param name="finishedAtUtc">When it ended, in UTC.</param>
    /// <returns>The record: time up when the clock ran out, quit when the player ended it.</returns>
    /// <exception cref="ArgumentException">The session is not an Endless one, or is still being played.</exception>
    public static ArcadeRunRecord ForEndless(ArcadeSession session, DateTime startedAtUtc, DateTime finishedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Rules.Mode != ArcadeMode.Endless || !session.IsOver)
        {
            throw new ArgumentException("An Endless run's record needs its finished Endless session.", nameof(session));
        }

        return new ArcadeRunRecord
        {
            Mode = ArcadeMode.Endless,
            Seed = session.Seed,
            Outcome = session.Timer.IsOut ? ArcadeRunOutcome.TimeUp : ArcadeRunOutcome.Quit,
            Score = session.Score,
            WordsFound = session.Words.Count,
            LongestWord = session.LongestWord,
            BestComboHundredths = session.Combo.BestMultiplierHundredths,
            Fevers = session.Fever.Count,
            LettersUsed = session.LettersUsed,
            PlayTime = session.Timer.Elapsed,
            StartedAtUtc = startedAtUtc,
            FinishedAtUtc = finishedAtUtc,
        };
    }
}
