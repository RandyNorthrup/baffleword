// <copyright file="DailyShareText.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using System.Globalization;
using System.Text;
using Baffleword.Core.Models;

/// <summary>
/// The plain text a player shares after a Daily: how they did, with no spoilers. It never names a word (not even the
/// longest), shows no board letters and no board code.
/// </summary>
/// <remarks>
/// <para>
/// Four lines, separated by <c>\n</c>:
/// </para>
/// <code>
/// Baffleword Daily 2026-10-20 · 4×4
/// 47 pts · 18/52 words (35%)
/// 🟩🟩🟨⬜⬜⬜
/// Longest: 6 letters · Streak 🔥 5
/// </code>
/// <para>
/// The squares show the board found in sixths: a green square for each whole sixth, a yellow one for a sixth begun,
/// and white for the rest, so 18 of 52 words (2.08 sixths) is two green, one yellow and three white. Everything the
/// squares say is also in the words on the line above, so the text reads the same where emoji don't render. The
/// streak is left out when it is 0.
/// </para>
/// </remarks>
public static class DailyShareText
{
    /// <summary>The number of squares in the completion row.</summary>
    public const int Squares = 6;

    /// <summary>A whole sixth of the board found (U+1F7E9 large green square).</summary>
    public const string FullSquare = "\U0001F7E9";

    /// <summary>A sixth of the board begun (U+1F7E8 large yellow square).</summary>
    public const string PartSquare = "\U0001F7E8";

    /// <summary>A sixth of the board not reached (U+2B1C white large square).</summary>
    public const string EmptySquare = "⬜";

    /// <summary>The streak's flame (U+1F525 fire).</summary>
    public const string Flame = "\U0001F525";

    private const string Dot = " · ";
    private const char Times = '×';
    private const char NewLine = '\n';
    private const char EmptySquareCharacter = '⬜';

    /// <summary>
    /// Builds the share text of a Daily attempt.
    /// </summary>
    /// <param name="result">The attempt.</param>
    /// <param name="streak">The streak to show (<see cref="DailyStreak.CurrentOn"/>); 0 leaves it out.</param>
    /// <returns>The share text: four lines separated by <c>\n</c>, with no trailing newline.</returns>
    public static string Build(DailyResult result, int streak)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentOutOfRangeException.ThrowIfNegative(streak);

        int size = GameModeConfig.ForMode(result.Board).GridSize;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Baffleword Daily {DailySeed.FormatDate(result.Date)}{Dot}{size}{Times}{size}").Append(NewLine);
        text.Append(CultureInfo.InvariantCulture, $"{result.Score} {(result.Score == 1 ? "pt" : "pts")}{Dot}{result.WordsFound}/{result.TotalWords} words ({Percent(result.WordsFound, result.TotalWords)}%)").Append(NewLine);
        text.Append(SquaresFor(result.WordsFound, result.TotalWords)).Append(NewLine);
        text.Append(result.LongestWordLength > 0
            ? string.Create(CultureInfo.InvariantCulture, $"Longest: {result.LongestWordLength} letters")
            : "Longest: none");
        if (streak > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"{Dot}Streak {Flame} {streak}");
        }

        return text.ToString();
    }

    /// <summary>
    /// Gets the completion row: <see cref="Squares"/> squares, one per sixth of the board's words.
    /// </summary>
    /// <param name="found">The words found.</param>
    /// <param name="total">The words on the board.</param>
    /// <returns>The squares, whole sixths first.</returns>
    public static string SquaresFor(int found, int total)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(found);
        ArgumentOutOfRangeException.ThrowIfNegative(total);

        int whole = 0;
        bool begun = false;
        if (total > 0)
        {
            int sixths = Math.Min(found, total) * Squares;
            whole = sixths / total;
            begun = whole < Squares && sixths % total != 0;
        }

        var row = new StringBuilder();
        for (int i = 0; i < Squares; i++)
        {
            if (i < whole)
            {
                row.Append(FullSquare);
            }
            else if (i == whole && begun)
            {
                row.Append(PartSquare);
            }
            else
            {
                row.Append(EmptySquareCharacter);
            }
        }

        return row.ToString();
    }

    /// <summary>
    /// Gets the share of the board found as a whole percentage, rounded half away from zero.
    /// </summary>
    /// <param name="found">The words found.</param>
    /// <param name="total">The words on the board.</param>
    /// <returns>The percentage; 0 for a board with no words.</returns>
    public static int Percent(int found, int total) =>
        total > 0 ? (int)Math.Round(found * 100m / total, MidpointRounding.AwayFromZero) : 0;
}
