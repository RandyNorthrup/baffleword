// <copyright file="HighScoreRowViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;

/// <summary>
/// One row of a high-score table: its rank, the score, the words found, a detail (the longest word, or a seeded
/// board's code), the completion and a date (when it was set, or a Daily's own date).
/// </summary>
/// <param name="Rank">The row's place in its table, 1 for the best.</param>
/// <param name="Score">The score.</param>
/// <param name="WordsFound">The words found.</param>
/// <param name="Detail">The longest word, or the board code of a seeded score.</param>
/// <param name="CompletionText">The share of the board found, for example "35.2%".</param>
/// <param name="DateText">The date, for example "Oct 20, 2026".</param>
public sealed record HighScoreRowViewModel(int Rank, int Score, int WordsFound, string Detail, string CompletionText, string DateText)
{
    /// <summary>Gets the rank as shown, for example "#1".</summary>
    public string RankText => string.Create(CultureInfo.InvariantCulture, $"#{Rank}");
}
