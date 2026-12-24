// <copyright file="DailyCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// One of today's three Daily boards on the Play hub. Unplayed, it offers Play; once its attempt is used it shows the
/// result and offers Share (a spoiler-free summary for the clipboard) and Practice (an unranked replay).
/// </summary>
public sealed class DailyCardViewModel : ViewModelBase
{
    /// <summary>The status of a Daily not played yet.</summary>
    public const string UnplayedStatus = "Not played";

    private readonly Func<string, Task<bool>> _copy;
    private string _shareStatusText = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyCardViewModel"/> class.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="date">The Daily's date.</param>
    /// <param name="result">The attempt already spent on this Daily, or <see langword="null"/> while it is unplayed.</param>
    /// <param name="streak">The live streak, for the share text.</param>
    /// <param name="launch">Starts a round with a setup: the Daily, or a Practice of its board.</param>
    /// <param name="copy">Copies text to the clipboard; reports whether it worked.</param>
    public DailyCardViewModel(GameMode board, DateOnly date, DailyResult? result, int streak, Func<GameSetup, Task> launch, Func<string, Task<bool>> copy)
    {
        ArgumentNullException.ThrowIfNull(launch);
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        ArgumentOutOfRangeException.ThrowIfNegative(streak);

        Board = board;
        Date = date;
        Result = result;
        Setup = GameSetup.Daily(board, date);
        Title = GameViewModel.GetModeDisplayName(board);
        GridSize = GameModeConfig.ForMode(board).GridSize;
        GridText = string.Create(CultureInfo.InvariantCulture, $"{GridSize} × {GridSize}");
        RulesText = string.Create(CultureInfo.InvariantCulture, $"{SetupCardViewModel.FormatTimer(Setup.TimerDuration)} timer · {Setup.MinimumWordLength}+ letters");
        PreviewCells = Enumerable.Range(0, GridSize * GridSize).ToList();
        ShareText = result is null ? string.Empty : DailyShareText.Build(result, streak);

        PlayCommand = new RelayCommand(() => _ = launch(Setup), () => !IsPlayed);
        PracticeCommand = new RelayCommand(() => _ = launch(GameSetup.Practice(board, Setup.BoardSeed!.Value)), () => IsPlayed);
        ShareCommand = new RelayCommand(() => _ = ShareAsync(), () => IsPlayed);

        AutomationName = result is null
            ? string.Create(CultureInfo.InvariantCulture, $"Play today's {Title} Daily: {GridSize} by {GridSize} board, one attempt")
            : string.Create(CultureInfo.InvariantCulture, $"Today's {Title} Daily, {StatusText}: {ScoreText}, {WordsText}");
    }

    /// <summary>
    /// Gets the board.
    /// </summary>
    public GameMode Board { get; }

    /// <summary>
    /// Gets the Daily's date.
    /// </summary>
    public DateOnly Date { get; }

    /// <summary>
    /// Gets the attempt spent on this Daily, or <see langword="null"/> while it is unplayed.
    /// </summary>
    public DailyResult? Result { get; }

    /// <summary>
    /// Gets the Daily setup the card plays.
    /// </summary>
    public GameSetup Setup { get; }

    /// <summary>
    /// Gets the card title, the board's name.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the number of rows (and columns) on the board.
    /// </summary>
    public int GridSize { get; }

    /// <summary>
    /// Gets the board size for display, for example "4 × 4".
    /// </summary>
    public string GridText { get; }

    /// <summary>
    /// Gets the Daily's rules in one line, for example "3:00 timer · 3+ letters".
    /// </summary>
    public string RulesText { get; }

    /// <summary>
    /// Gets one item per board cell, for the card's miniature board.
    /// </summary>
    public IReadOnlyList<int> PreviewCells { get; }

    /// <summary>
    /// Gets the miniature board's width and height, within its 32 px.
    /// </summary>
    public double PreviewSize => SetupCardViewModel.PreviewSizeWithin(32, GridSize);

    /// <summary>
    /// Gets a value indicating whether the Daily's attempt is used.
    /// </summary>
    public bool IsPlayed => Result is not null;

    /// <summary>
    /// Gets a value indicating whether the Daily can still be played.
    /// </summary>
    public bool IsUnplayed => Result is null;

    /// <summary>
    /// Gets a value indicating whether the attempt ran to the end of its timer (it counts toward the streak).
    /// </summary>
    public bool IsCompleted => Result?.Outcome == DailyOutcome.Completed;

    /// <summary>
    /// Gets how the Daily stands: "Not played", "Completed", "Quit early" or "Unfinished" (the game closed mid-round).
    /// </summary>
    public string StatusText => Result?.Outcome switch
    {
        null => UnplayedStatus,
        DailyOutcome.Completed => "Completed",
        DailyOutcome.Quit => "Quit early",
        _ => "Unfinished",
    };

    /// <summary>
    /// Gets the score, for example "47 pts"; empty while unplayed.
    /// </summary>
    public string ScoreText => Result is { } result ? FormatPoints(result.Score) : string.Empty;

    /// <summary>
    /// Gets the words found, for example "18 of 52 words · 35%"; empty while unplayed.
    /// </summary>
    public string WordsText => Result is { } result
        ? string.Create(CultureInfo.InvariantCulture, $"{result.WordsFound} of {result.TotalWords} words · {DailyShareText.Percent(result.WordsFound, result.TotalWords)}%")
        : string.Empty;

    /// <summary>
    /// Gets the longest word's length (never the word: no spoilers), for example "Longest: 6 letters"; empty while
    /// unplayed.
    /// </summary>
    public string LongestText => Result is { } result ? FormatLongest(result.LongestWordLength) : string.Empty;

    /// <summary>
    /// Gets the text Share copies (<see cref="DailyShareText"/>); empty while unplayed.
    /// </summary>
    public string ShareText { get; }

    /// <summary>
    /// Gets what happened when the result was last copied; empty until then.
    /// </summary>
    public string ShareStatusText
    {
        get
        {
            return _shareStatusText;
        }

        private set
        {
            if (SetProperty(ref _shareStatusText, value))
            {
                OnPropertyChanged(nameof(ShareLabel));
            }
        }
    }

    /// <summary>
    /// Gets the Share button's label: "Share", then "Copied!" (or "Try Again" when the clipboard failed), so the card
    /// confirms the copy without changing size.
    /// </summary>
    public string ShareLabel => _shareStatusText.Length == 0 ? "Share" : _shareStatusText;

    /// <summary>
    /// Gets the card's accessible name.
    /// </summary>
    public string AutomationName { get; }

    /// <summary>
    /// Gets the command that plays the Daily (unplayed only).
    /// </summary>
    public ICommand PlayCommand { get; }

    /// <summary>
    /// Gets the command that copies the result to share (played only).
    /// </summary>
    public ICommand ShareCommand { get; }

    /// <summary>
    /// Gets the command that replays the board unranked (played only).
    /// </summary>
    public ICommand PracticeCommand { get; }

    private static string FormatPoints(int score) => score == 1
        ? "1 pt"
        : string.Create(CultureInfo.InvariantCulture, $"{score} pts");

    private static string FormatLongest(int letters) => letters > 0
        ? string.Create(CultureInfo.InvariantCulture, $"Longest: {letters} letters")
        : "Longest: none";

    private async Task ShareAsync()
    {
        if (!IsPlayed)
        {
            return;
        }

        ShareStatusText = await _copy(ShareText).ConfigureAwait(true) ? "Copied!" : "Try Again";
    }
}
