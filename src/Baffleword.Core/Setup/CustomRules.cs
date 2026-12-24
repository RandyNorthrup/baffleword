// <copyright file="CustomRules.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using System.Globalization;
using Baffleword.Core.Models;

/// <summary>
/// The rules a <see cref="PlayStyle.Custom"/> round may choose: a timer of 1 to 10 whole minutes or no timer at all,
/// and a minimum word length of 3 to 5 letters that the board can hold. Every Custom <see cref="GameSetup"/> is
/// checked against them, so a stored or hand-made setup can never ask for anything the setup screen cannot offer.
/// </summary>
public static class CustomRules
{
    /// <summary>
    /// The shortest timer a Custom round may use, in minutes.
    /// </summary>
    public const int ShortestTimerMinutes = 1;

    /// <summary>
    /// The longest timer a Custom round may use, in minutes.
    /// </summary>
    public const int LongestTimerMinutes = 10;

    /// <summary>
    /// The lowest minimum word length a Custom round may use.
    /// </summary>
    public const int ShortestMinimumWordLength = 3;

    /// <summary>
    /// The highest minimum word length a Custom round may use.
    /// </summary>
    public const int LongestMinimumWordLength = 5;

    /// <summary>
    /// The timer a new Custom setup starts with, in minutes.
    /// </summary>
    public const int DefaultTimerMinutes = 3;

    /// <summary>
    /// Gets the timers the setup screen offers, in minutes: 1 to 10. "No timer" is offered as well.
    /// </summary>
    public static IReadOnlyList<int> TimerMinutes { get; } =
        [.. Enumerable.Range(ShortestTimerMinutes, LongestTimerMinutes - ShortestTimerMinutes + 1)];

    /// <summary>
    /// Gets the Custom setup a player starts from before choosing anything: the Standard board, a 3-minute timer, the
    /// board's official minimum word length and hints on.
    /// </summary>
    public static GameSetup DefaultSetup { get; } = GameSetup.Custom(
        GameMode.Standard,
        TimeSpan.FromMinutes(DefaultTimerMinutes),
        GameModeConfig.Standard.MinWordLength,
        hintsEnabled: true);

    /// <summary>
    /// Gets the minimum word lengths a Custom round on <paramref name="board"/> may use: 3 to 5, and never more letters
    /// than the board has dice.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The allowed minimum word lengths, shortest first.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static IReadOnlyList<int> MinimumWordLengths(GameMode board)
    {
        int dice = DiceOn(board);
        int longest = Math.Min(LongestMinimumWordLength, dice);
        return [.. Enumerable.Range(ShortestMinimumWordLength, Math.Max(0, longest - ShortestMinimumWordLength + 1))];
    }

    /// <summary>
    /// Checks a timer against the Custom rules.
    /// </summary>
    /// <param name="timerDuration">The timer, or <see langword="null"/> for no timer.</param>
    /// <returns><see langword="null"/> when the timer is allowed; otherwise the reason it is not.</returns>
    public static string? CheckTimer(TimeSpan? timerDuration)
    {
        if (timerDuration is not { } timer)
        {
            return null;
        }

        bool wholeMinutes = timer.Ticks % TimeSpan.TicksPerMinute == 0;
        double minutes = timer.TotalMinutes;
        return wholeMinutes && minutes >= ShortestTimerMinutes && minutes <= LongestTimerMinutes
            ? null
            : string.Create(
                CultureInfo.InvariantCulture,
                $"A Custom round's timer is {ShortestTimerMinutes} to {LongestTimerMinutes} whole minutes, or no timer, not {FormatTimer(timer)}.");
    }

    /// <summary>
    /// Checks a minimum word length against the Custom rules for a board.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <returns><see langword="null"/> when the length is allowed; otherwise the reason it is not.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static string? CheckMinimumWordLength(GameMode board, int minimumWordLength)
    {
        IReadOnlyList<int> allowed = MinimumWordLengths(board);
        return allowed.Contains(minimumWordLength)
            ? null
            : string.Create(
                CultureInfo.InvariantCulture,
                $"A Custom round on the {board} board needs a minimum word length of {allowed[0]} to {allowed[^1]} letters, not {minimumWordLength}.");
    }

    /// <summary>
    /// Checks a board, timer and minimum word length together, for the setup screen.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timerDuration">The timer, or <see langword="null"/> for no timer.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <returns>Every reason the rules are not allowed; empty when they are.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static IReadOnlyList<string> Validate(GameMode board, TimeSpan? timerDuration, int minimumWordLength)
    {
        List<string> problems = [];
        if (CheckTimer(timerDuration) is { } timerProblem)
        {
            problems.Add(timerProblem);
        }

        if (CheckMinimumWordLength(board, minimumWordLength) is { } lengthProblem)
        {
            problems.Add(lengthProblem);
        }

        return problems;
    }

    /// <summary>
    /// Checks a board, timer, minimum word length and display variants together, for the setup screen: everything
    /// <see cref="Validate(GameMode, TimeSpan?, int)"/> checks, and the variant rules (<see cref="VariantRules"/>), so
    /// turning on Numbers and Cipher together is refused with its reason.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timerDuration">The timer, or <see langword="null"/> for no timer.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <param name="variants">The display variants chosen.</param>
    /// <returns>Every reason the rules are not allowed; empty when they are.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static IReadOnlyList<string> Validate(GameMode board, TimeSpan? timerDuration, int minimumWordLength, GameVariants variants)
    {
        List<string> problems = [.. Validate(board, timerDuration, minimumWordLength)];
        if (VariantRules.Check(PlayStyle.Custom, variants) is { } variantProblem)
        {
            problems.Add(variantProblem);
        }

        return problems;
    }

    private static int DiceOn(GameMode board)
    {
        if (!Enum.IsDefined(board))
        {
            throw new ArgumentOutOfRangeException(nameof(board), board, "Unknown board.");
        }

        int size = GameModeConfig.ForMode(board).GridSize;
        return size * size;
    }

    private static string FormatTimer(TimeSpan timer) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)timer.TotalMinutes}:{timer.Seconds:00}");
}
