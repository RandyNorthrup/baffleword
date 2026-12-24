// <copyright file="RemainingWordsGroupViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Models;

/// <summary>
/// One row of the Casual words-left panel: the words of one length, for example "6 letters · 2 left". When the last
/// word of the length is found the row turns complete and shows a tick.
/// </summary>
public sealed class RemainingWordsGroupViewModel : ViewModelBase
{
    private int _found;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemainingWordsGroupViewModel"/> class.
    /// </summary>
    /// <param name="group">The length group's counts.</param>
    public RemainingWordsGroupViewModel(WordLengthGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Length = group.Length;
        Total = group.Total;
        _found = group.Found;
        LengthText = string.Create(CultureInfo.InvariantCulture, $"{Length} letters");
    }

    /// <summary>
    /// Gets the word length.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets the number of words of this length on the board.
    /// </summary>
    public int Total { get; }

    /// <summary>
    /// Gets the number found so far.
    /// </summary>
    public int Found
    {
        get
        {
            return _found;
        }

        private set
        {
            if (SetProperty(ref _found, value))
            {
                OnPropertyChanged(nameof(Remaining));
                OnPropertyChanged(nameof(IsComplete));
                OnPropertyChanged(nameof(Text));
                OnPropertyChanged(nameof(CountText));
                OnPropertyChanged(nameof(AutomationName));
                OnPropertyChanged(nameof(Progress));
            }
        }
    }

    /// <summary>
    /// Gets the number still to find.
    /// </summary>
    public int Remaining => Math.Max(0, Total - Found);

    /// <summary>
    /// Gets a value indicating whether every word of this length has been found.
    /// </summary>
    public bool IsComplete => Remaining == 0;

    /// <summary>
    /// Gets the fraction found, from 0 to 1.
    /// </summary>
    public double Progress => Total > 0 ? Math.Clamp((double)Found / Total, 0.0, 1.0) : 1.0;

    /// <summary>
    /// Gets the length label, for example "6 letters".
    /// </summary>
    public string LengthText { get; }

    /// <summary>
    /// Gets the count label: "2 left", or "all 5" once complete.
    /// </summary>
    public string CountText => IsComplete
        ? string.Create(CultureInfo.InvariantCulture, $"all {Total}")
        : string.Create(CultureInfo.InvariantCulture, $"{Remaining} left");

    /// <summary>
    /// Gets the whole row as one line, for example "6 letters · 2 left".
    /// </summary>
    public string Text => LengthText + " · " + CountText;

    /// <summary>
    /// Gets the row's accessible name.
    /// </summary>
    public string AutomationName => IsComplete
        ? string.Create(CultureInfo.InvariantCulture, $"{Length}-letter words: all {Total} found")
        : string.Create(CultureInfo.InvariantCulture, $"{Length}-letter words: {Remaining} of {Total} left");

    /// <summary>
    /// Counts one more word of this length found.
    /// </summary>
    /// <returns><see langword="true"/> if that word completed the group.</returns>
    internal bool CountFound()
    {
        if (IsComplete)
        {
            return false;
        }

        Found++;
        return IsComplete;
    }
}
