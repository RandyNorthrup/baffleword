// <copyright file="WordsLeftViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using Baffleword.Core.Models;

/// <summary>
/// The Casual HUD's words-left panel: the board's words grouped by length ("6 letters · 2 left"), updated live as words
/// are found, and the overall count ("12 of 47 found"). Built from a round whose board was solved when it started.
/// </summary>
public sealed class WordsLeftViewModel : ViewModelBase
{
    private readonly HashSet<string> _boardWords;
    private readonly HashSet<string> _counted;
    private int _foundCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="WordsLeftViewModel"/> class.
    /// </summary>
    /// <param name="round">The round; its board must be solved (<see cref="GameRound.AllPossibleWords"/>).</param>
    /// <exception cref="ArgumentException">The round's board is not solved.</exception>
    public WordsLeftViewModel(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        IReadOnlyList<string> words = round.AllPossibleWords
            ?? throw new ArgumentException("The words-left panel needs the board's words.", nameof(round));

        _boardWords = new HashSet<string>(words, StringComparer.OrdinalIgnoreCase);
        _counted = new HashSet<string>(
            round.SubmittedWords.Where(w => w.Status == WordStatus.Valid).Select(w => w.Word).Where(_boardWords.Contains),
            StringComparer.OrdinalIgnoreCase);
        TotalCount = _boardWords.Count;
        _foundCount = _counted.Count;
        Groups = [.. round.RemainingWordsByLength().Select(group => new RemainingWordsGroupViewModel(group))];
    }

    /// <summary>
    /// Gets one row per word length on the board, shortest first.
    /// </summary>
    public ObservableCollection<RemainingWordsGroupViewModel> Groups { get; }

    /// <summary>
    /// Gets the number of words on the board.
    /// </summary>
    public int TotalCount { get; }

    /// <summary>
    /// Gets the number of the board's words found so far.
    /// </summary>
    public int FoundCount
    {
        get
        {
            return _foundCount;
        }

        private set
        {
            if (SetProperty(ref _foundCount, value))
            {
                OnPropertyChanged(nameof(LeftCount));
                OnPropertyChanged(nameof(SummaryText));
                OnPropertyChanged(nameof(CountText));
                OnPropertyChanged(nameof(Completion));
                OnPropertyChanged(nameof(IsBoardCleared));
            }
        }
    }

    /// <summary>
    /// Gets the number of the board's words still to find.
    /// </summary>
    public int LeftCount => Math.Max(0, TotalCount - FoundCount);

    /// <summary>
    /// Gets the fraction of the board's words found, from 0 to 1.
    /// </summary>
    public double Completion => TotalCount > 0 ? Math.Clamp((double)FoundCount / TotalCount, 0.0, 1.0) : 0.0;

    /// <summary>
    /// Gets the found count against the total, for example "12 / 47".
    /// </summary>
    public string CountText => string.Create(CultureInfo.InvariantCulture, $"{FoundCount} / {TotalCount}");

    /// <summary>
    /// Gets the overall line, for example "35 words left" or "Board cleared!".
    /// </summary>
    public string SummaryText
    {
        get
        {
            if (IsBoardCleared)
            {
                return "Board cleared!";
            }

            return LeftCount == 1 ? "1 word left" : string.Create(CultureInfo.InvariantCulture, $"{LeftCount} words left");
        }
    }

    /// <summary>
    /// Gets a value indicating whether every word on the board has been found.
    /// </summary>
    public bool IsBoardCleared => TotalCount > 0 && LeftCount == 0;

    /// <summary>
    /// Counts a found word.
    /// </summary>
    /// <param name="word">The word, in any case.</param>
    /// <returns>What the word did to the panel.</returns>
    public WordsLeftChange CountFound(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (!_boardWords.Contains(word) || !_counted.Add(word))
        {
            return WordsLeftChange.None;
        }

        FoundCount++;
        bool groupDone = Groups.FirstOrDefault(group => group.Length == word.Length)?.CountFound() ?? false;
        if (IsBoardCleared)
        {
            return WordsLeftChange.BoardCleared;
        }

        return groupDone ? WordsLeftChange.GroupCompleted : WordsLeftChange.Counted;
    }
}
