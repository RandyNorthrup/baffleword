// <copyright file="MathRecordsViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.Core.Numeracy;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;

/// <summary>Local math statistics and the Tournament tables for each puzzle and board size.</summary>
public sealed class MathRecordsViewModel : ViewModelBase, IEscapeHandler
{
    private readonly MathHistory _history;
    private int _generation;
    private int _mode;
    private int _size;

    /// <summary>Initializes a new instance of the <see cref="MathRecordsViewModel"/> class.</summary>
    /// <param name="history">Local math results.</param>
    /// <param name="navigation">Return to the screen that opened records.</param>
    public MathRecordsViewModel(MathHistory history, INavigationService navigation)
    {
        _history = history;
        ArgumentNullException.ThrowIfNull(navigation);
        Modes = [.. MathGameViewModel.Choices.Take(4).Select((label, i) => new StatisticsFilterViewModel(i, label, ChooseMode))];
        Sizes = [.. MathGameViewModel.Sizes.Select((label, i) => new StatisticsFilterViewModel(i, label, ChooseSize))];
        BackCommand = new RelayCommand(() =>
        {
            if (!navigation.GoBack())
            {
                navigation.NavigateTo<MainMenuViewModel>();
            }
        });
        Select(0, 0);
    }

    /// <summary>Gets the four puzzle tables.</summary>
    public IReadOnlyList<StatisticsFilterViewModel> Modes { get; }

    /// <summary>Gets the board sizes.</summary>
    public IReadOnlyList<StatisticsFilterViewModel> Sizes { get; }

    /// <summary>Gets the statistics caption.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>Gets the Tournament rows for this table.</summary>
    public IReadOnlyList<MathScore> Scores { get; private set; } = [];

    /// <summary>Gets the text when the Tournament table is empty.</summary>
    public string Empty { get; private set; } = string.Empty;

    /// <summary>Gets the return command.</summary>
    public ICommand BackCommand { get; }

    /// <summary>Opens the table matching the source screen.</summary>
    /// <param name="navigation">Navigation service.</param>
    /// <param name="mode">Puzzle index.</param>
    /// <param name="size">Size index.</param>
    public static void Open(INavigationService navigation, int mode = 0, int size = 0)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        navigation.NavigateToPreservingCurrent<MathRecordsViewModel>();
        if (navigation.CurrentViewModel is MathRecordsViewModel records && (mode != 0 || size != 0))
        {
            records.Select(mode, size);
        }
    }

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    private void ChooseMode(StatisticsFilterViewModel tab) => Select(tab.Value!.Value, _size);

    private void ChooseSize(StatisticsFilterViewModel tab) => Select(_mode, tab.Value!.Value);

    private void Select(int mode, int size)
    {
        _mode = Math.Clamp(mode, 0, Modes.Count - 1);
        _size = Math.Clamp(size, 0, Sizes.Count - 1);
        foreach (StatisticsFilterViewModel tab in Modes)
        {
            tab.IsSelected = tab.Value == _mode;
        }

        foreach (StatisticsFilterViewModel tab in Sizes)
        {
            tab.IsSelected = tab.Value == _size;
        }

        _ = LoadAsync(++_generation);
    }

    private async Task LoadAsync(int generation)
    {
        try
        {
            MathRecordBook book = await _history.StandingsAsync((MathPuzzleMode)_mode, _size + 4).ConfigureAwait(true);
            if (generation != _generation)
            {
                return;
            }

            Summary = book.Rounds == 0 ? "Your first finished round starts this record." : $"{book.Rounds} played   ·   Best {book.Best:N0}   ·   {book.Percent}% of goals   ·   Longest path {book.Longest}";
            Scores = book.Leaders;
            Empty = Scores.Count == 0 ? "Finish a Tournament round on this board size to place here." : string.Empty;
        }
        catch (SqliteException)
        {
            if (generation != _generation)
            {
                return;
            }

            Summary = "Your local records couldn’t be read.";
            Scores = [];
            Empty = string.Empty;
        }

        OnPropertyChanged(string.Empty);
    }
}
