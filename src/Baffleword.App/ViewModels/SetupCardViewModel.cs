// <copyright file="SetupCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// One card on the Play hub: a setup the player can start, with its board size, timer and minimum word length (and,
/// for styles that allow hints, whether they are on).
/// </summary>
public sealed class SetupCardViewModel : ViewModelBase
{
    /// <summary>
    /// The action label of a card that starts its round.
    /// </summary>
    public const string PlayAction = "Play";

    private bool _isLastPlayed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupCardViewModel"/> class.
    /// </summary>
    /// <param name="setup">The setup the card starts (or, for the Custom card, the rules it shows).</param>
    /// <param name="title">The card title, for example "Standard".</param>
    /// <param name="description">A one-line description.</param>
    /// <param name="play">Runs the card's action with its setup: starts a round, or opens the Custom setup screen.</param>
    /// <param name="actionText">The action label on the card; "Play" by default.</param>
    public SetupCardViewModel(GameSetup setup, string title, string description, Func<GameSetup, Task> play, string actionText = PlayAction)
    {
        ArgumentNullException.ThrowIfNull(play);
        Setup = setup ?? throw new ArgumentNullException(nameof(setup));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionText);

        Title = title;
        Description = description;
        ActionText = actionText;
        GridSize = GameModeConfig.ForMode(setup.Board).GridSize;
        GridText = string.Create(CultureInfo.InvariantCulture, $"{GridSize} × {GridSize}");
        TimerText = FormatTimer(setup.TimerDuration);
        MinimumLengthText = string.Create(CultureInfo.InvariantCulture, $"{setup.MinimumWordLength}+ letters");
        ShowsHints = GameSetup.AllowsHints(setup.Style);
        HintsText = setup.HintsEnabled ? "On" : "Off";
        PreviewCells = Enumerable.Range(0, GridSize * GridSize).ToList();
        string timer = setup.TimerDuration is null ? "no timer" : TimerText + " timer";
        string hints = string.Empty;
        if (ShowsHints)
        {
            hints = setup.HintsEnabled ? ", hints on" : ", hints off";
        }

        AutomationName = string.Create(
            CultureInfo.InvariantCulture,
            $"{actionText} {title}: {GridSize} by {GridSize} board, {timer}, words of {setup.MinimumWordLength} or more letters{hints}");
        PlayCommand = new RelayCommand(() => _ = play(Setup));
    }

    /// <summary>
    /// Gets the setup the card starts.
    /// </summary>
    public GameSetup Setup { get; }

    /// <summary>
    /// Gets the card title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the one-line description.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the action label, for example "Play" or "Set Up".
    /// </summary>
    public string ActionText { get; }

    /// <summary>
    /// Gets the number of rows (and columns) on the board.
    /// </summary>
    public int GridSize { get; }

    /// <summary>
    /// Gets the board size for display, for example "4 × 4".
    /// </summary>
    public string GridText { get; }

    /// <summary>
    /// Gets the round timer for display, for example "3:00", or "No timer".
    /// </summary>
    public string TimerText { get; }

    /// <summary>
    /// Gets the minimum word length for display, for example "3+ letters".
    /// </summary>
    public string MinimumLengthText { get; }

    /// <summary>
    /// Gets a value indicating whether the card shows its hints rule (styles that allow hints).
    /// </summary>
    public bool ShowsHints { get; }

    /// <summary>
    /// Gets the hints rule for display: "On" or "Off".
    /// </summary>
    public string HintsText { get; }

    /// <summary>
    /// Gets one item per board cell, for the card's miniature board.
    /// </summary>
    public IReadOnlyList<int> PreviewCells { get; }

    /// <summary>
    /// Gets the miniature board's width and height: the most of its 44 px that gives every cell the same whole number
    /// of pixels, so its last row and column are never cut.
    /// </summary>
    public double PreviewSize => PreviewSizeWithin(44, GridSize);

    /// <summary>
    /// Gets the card's accessible name: what it starts, in words.
    /// </summary>
    public string AutomationName { get; }

    /// <summary>
    /// Gets a value indicating whether this is the setup the player chose last time.
    /// </summary>
    public bool IsLastPlayed
    {
        get => _isLastPlayed;
        internal set => SetProperty(ref _isLastPlayed, value);
    }

    /// <summary>
    /// Gets the command that runs the card's action with <see cref="Setup"/>.
    /// </summary>
    public ICommand PlayCommand { get; }

    /// <summary>
    /// Formats a timer for a card: "3:00", or "No timer" for an untimed round.
    /// </summary>
    /// <param name="timer">The timer, or <see langword="null"/>.</param>
    /// <returns>The display text.</returns>
    internal static string FormatTimer(TimeSpan? timer) => timer is { } value
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)value.TotalMinutes}:{value.Seconds:00}")
        : "No timer";

    /// <summary>
    /// Gets the largest square within a space that divides into whole-pixel cells.
    /// </summary>
    /// <param name="space">The space's width and height, in pixels.</param>
    /// <param name="cells">The cells on a side.</param>
    /// <returns>The square's width and height.</returns>
    internal static double PreviewSizeWithin(int space, int cells) => space - (space % cells);
}
