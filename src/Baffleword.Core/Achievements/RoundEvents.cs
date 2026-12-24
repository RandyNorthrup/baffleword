// <copyright file="RoundEvents.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;

/// <summary>
/// The achievement events a completed round raises for the Casual, Custom, rotate, Daily, Seeded, Numbers and Cipher
/// achievements. Each event adds one to a running-total counter in the catalog, and that counter's achievement unlocks
/// at 1.
/// </summary>
/// <remarks>
/// <para>
/// A round "finishes" when it ends with results: a timed round when its timer has run out, an untimed round when the
/// player finishes it with at least <see cref="MinimumWordsToFinishUntimed"/> valid word. A round left through the
/// pause menu never reaches here (a quit Daily keeps its score in the Daily records, but raises nothing). The word
/// minimum keeps "finish a board" from being had by pressing Finish at once.
/// </para>
/// <para>
/// The Daily streak is not a round event: the Daily records report it to <see cref="Daily.DailyStreak.BestStreakCounter"/>.
/// </para>
/// <para>
/// The variant achievements count in every style that offers the variant (Tournament, board codes and Custom). The two
/// long-word feats, Number Cruncher and Enigma, need a round without hints, because a hint's ghost trail shows a word's
/// whole path; the classic Long Word is kept to Tournament for the same reason.
/// </para>
/// </remarks>
public static class RoundEvents
{
    /// <summary>The counter of Numbers rounds finished (By the Numbers).</summary>
    public const string NumbersRoundsFinished = "numbers.rounds-finished";

    /// <summary>The counter of Numbers rounds with a long word found without hints (Number Cruncher).</summary>
    public const string NumbersLongWords = "numbers.long-words";

    /// <summary>The counter of Cipher rounds finished with every letter on the board revealed (Codebreaker).</summary>
    public const string CipherFullReveals = "cipher.full-reveals";

    /// <summary>The counter of Cipher rounds with a long word found early, without hints (Enigma).</summary>
    public const string CipherEnigmaWords = "cipher.enigma-words";

    /// <summary>The letters a word needs for Number Cruncher and Enigma (a two-letter tile counts both).</summary>
    public const int VariantLongWordLength = 7;

    /// <summary>
    /// Enigma's word must be found while fewer than this many letters are revealed (counted before the word reveals its
    /// own).
    /// </summary>
    public const int EnigmaRevealLimit = 10;

    /// <summary>The counter of Daily rounds played to the end (Daily Bread).</summary>
    public const string DailiesCompleted = "daily.completed";

    /// <summary>The counter of Daily rounds that found at least half the board (Daily Devotion).</summary>
    public const string DailyHalfBoards = "daily.half-boards";

    /// <summary>The counter of Daily rounds started between midnight and 4 AM local time (Night Owl).</summary>
    public const string DailyNightPlays = "daily.night-plays";

    /// <summary>The counter of rounds played from a typed board code (Sharing Is Caring).</summary>
    public const string SharedBoardsPlayed = "seeded.shared-boards-played";

    /// <summary>The share of a Daily board, in percent, that Daily Devotion needs.</summary>
    public const double HalfBoardPercentage = 50.0;

    /// <summary>The local hour a Daily must start before to count for Night Owl (it counts from midnight).</summary>
    public const int NightOwlEndHour = 4;

    /// <summary>The counter of Casual boards finished (Take Your Time).</summary>
    public const string UntimedBoardsFinished = "casual.untimed-boards-finished";

    /// <summary>The counter of Casual boards where every word was found (Full Sweep).</summary>
    public const string FullSweeps = "casual.full-sweeps";

    /// <summary>The counter of Casual boards finished without hints (Unassisted).</summary>
    public const string HintFreeBoardsFinished = "casual.hint-free-boards-finished";

    /// <summary>The counter of Custom games played (Architect).</summary>
    public const string CustomGamesPlayed = "custom.games-played";

    /// <summary>The counter of Custom rounds finished on a 10-minute timer (Long Haul).</summary>
    public const string TenMinuteRoundsFinished = "custom.ten-minute-rounds-finished";

    /// <summary>The counter of 6x6 Custom rounds finished with minimum word length 5 (Purist).</summary>
    public const string PuristRoundsFinished = "custom.purist-rounds-finished";

    /// <summary>The counter of rounds with at least <see cref="FreshPerspectiveRotations"/> rotations (Fresh Perspective).</summary>
    public const string TenRotationRounds = "board.ten-rotation-rounds";

    /// <summary>The valid words an untimed round needs before finishing it counts.</summary>
    public const int MinimumWordsToFinishUntimed = 1;

    /// <summary>The rotations in one round that Fresh Perspective needs.</summary>
    public const int FreshPerspectiveRotations = 10;

    /// <summary>The Custom timer Long Haul needs, in minutes.</summary>
    public const int LongHaulTimerMinutes = 10;

    /// <summary>The board Purist needs.</summary>
    public const GameMode PuristBoard = GameMode.SuperBoard;

    /// <summary>The minimum word length Purist needs.</summary>
    public const int PuristMinimumWordLength = 5;

    /// <summary>
    /// Gets every counter <see cref="For"/> can raise.
    /// </summary>
    public static IReadOnlyList<string> AllCounters { get; } =
    [
        UntimedBoardsFinished,
        FullSweeps,
        HintFreeBoardsFinished,
        CustomGamesPlayed,
        TenMinuteRoundsFinished,
        PuristRoundsFinished,
        TenRotationRounds,
        DailiesCompleted,
        DailyHalfBoards,
        DailyNightPlays,
        SharedBoardsPlayed,
        NumbersRoundsFinished,
        NumbersLongWords,
        CipherFullReveals,
        CipherEnigmaWords,
    ];

    /// <summary>
    /// Lists the events a completed round raises.
    /// </summary>
    /// <param name="round">The completed round, with its board solved.</param>
    /// <returns>The counter IDs to add one to, each at most once.</returns>
    public static IReadOnlyList<string> For(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        List<string> events = [];
        GameSetup setup = round.Setup;
        bool finished = IsFinished(round);

        if (setup.Style == PlayStyle.Casual)
        {
            if (finished && !round.IsTimed)
            {
                events.Add(UntimedBoardsFinished);
            }

            if (IsFullSweep(round))
            {
                events.Add(FullSweeps);
            }

            if (finished && round.HintsUsed == 0)
            {
                events.Add(HintFreeBoardsFinished);
            }
        }

        if (setup.Style == PlayStyle.Custom)
        {
            events.Add(CustomGamesPlayed);
            if (finished && setup.TimerDuration == TimeSpan.FromMinutes(LongHaulTimerMinutes))
            {
                events.Add(TenMinuteRoundsFinished);
            }

            if (finished && setup.Board == PuristBoard && setup.MinimumWordLength == PuristMinimumWordLength)
            {
                events.Add(PuristRoundsFinished);
            }
        }

        if (setup.Style == PlayStyle.Daily && finished)
        {
            AddDailyEvents(round, events);
        }

        // A board code is played as a seeded Tournament round; a Practice replay is seeded too, but no code was typed.
        if (setup.Style == PlayStyle.Tournament && setup.IsSeeded && finished)
        {
            events.Add(SharedBoardsPlayed);
        }

        if (setup.IsNumbers)
        {
            AddNumbersEvents(round, finished, events);
        }

        if (setup.IsCipher)
        {
            AddCipherEvents(round, finished, events);
        }

        if (round.Rotations >= FreshPerspectiveRotations)
        {
            events.Add(TenRotationRounds);
        }

        return events;
    }

    /// <summary>
    /// Gets a value indicating whether a Cipher round found a word of <see cref="VariantLongWordLength"/> letters or
    /// more while fewer than <see cref="EnigmaRevealLimit"/> letters were revealed, replaying its reveals in the order
    /// the words were found. Hints are not checked here.
    /// </summary>
    /// <param name="round">The round.</param>
    /// <returns><see langword="true"/> if such a word was found.</returns>
    public static bool FoundEnigmaWord(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        CipherBoard cipher = CipherBoard.Start(round.Board, CipherBoard.SeedFor(round));
        foreach (WordResult word in round.SubmittedWords)
        {
            if (word.Status != WordStatus.Valid)
            {
                continue;
            }

            if (word.Word.Length >= VariantLongWordLength && cipher.RevealedCount < EnigmaRevealLimit)
            {
                return true;
            }

            cipher.Reveal(word.Word);
        }

        return false;
    }

    /// <summary>
    /// Gets a value indicating whether a round started in the Night Owl window: from midnight until
    /// <see cref="NightOwlEndHour"/> on the player's local clock.
    /// </summary>
    /// <param name="round">The round.</param>
    /// <returns><see langword="true"/> if it started between 00:00 and 03:59:59 local time.</returns>
    public static bool StartedAtNight(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.StartedAtLocal.Hour < NightOwlEndHour;
    }

    /// <summary>
    /// Gets a value indicating whether a completed round counts as finished: a timed round whose timer ran out, or an
    /// untimed round with at least <see cref="MinimumWordsToFinishUntimed"/> valid word.
    /// </summary>
    /// <param name="round">The completed round.</param>
    /// <returns><see langword="true"/> if the round was finished.</returns>
    public static bool IsFinished(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.IsTimed ? round.IsOutOfTime : round.ValidWordCount >= MinimumWordsToFinishUntimed;
    }

    /// <summary>
    /// Gets a value indicating whether every word on the round's board was found.
    /// </summary>
    /// <param name="round">The completed round, with its board solved.</param>
    /// <returns><see langword="true"/> if the board had words and the player found all of them.</returns>
    public static bool IsFullSweep(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        IReadOnlyList<WordLengthGroup> groups = round.RemainingWordsByLength();
        return groups.Count > 0 && groups.All(group => group.IsComplete);
    }

    private static void AddNumbersEvents(GameRound round, bool finished, List<string> events)
    {
        if (finished)
        {
            events.Add(NumbersRoundsFinished);
        }

        if (round.HintsUsed == 0 && round.SubmittedWords.Any(word => word.Status == WordStatus.Valid && word.Word.Length >= VariantLongWordLength))
        {
            events.Add(NumbersLongWords);
        }
    }

    private static void AddCipherEvents(GameRound round, bool finished, List<string> events)
    {
        if (finished && CipherBoard.Replay(round).IsComplete)
        {
            events.Add(CipherFullReveals);
        }

        if (round.HintsUsed == 0 && FoundEnigmaWord(round))
        {
            events.Add(CipherEnigmaWords);
        }
    }

    private static void AddDailyEvents(GameRound round, List<string> events)
    {
        events.Add(DailiesCompleted);
        if (round.CompletionPercentage >= HalfBoardPercentage)
        {
            events.Add(DailyHalfBoards);
        }

        if (StartedAtNight(round))
        {
            events.Add(DailyNightPlays);
        }
    }
}
