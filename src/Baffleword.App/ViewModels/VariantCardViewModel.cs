// <copyright file="VariantCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// A quick card in the Play hub's Variants row: Numbers or Cipher on the board the player picks, under the official
/// Tournament rules and ranked in the variant's own high-score table.
/// </summary>
public sealed class VariantCardViewModel : ViewModelBase
{
    private static readonly GameMode[] _boards = [GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard];

    private GameMode _board = GameMode.Standard;
    private bool _isLastPlayed;

    /// <summary>
    /// Initializes a new instance of the <see cref="VariantCardViewModel"/> class.
    /// </summary>
    /// <param name="variant">The display variant: <see cref="GameVariants.Numbers"/> or <see cref="GameVariants.Cipher"/>.</param>
    /// <param name="description">One line on what the variant does.</param>
    /// <param name="launch">Starts a round with a setup.</param>
    /// <exception cref="ArgumentException"><paramref name="variant"/> is not one display variant.</exception>
    public VariantCardViewModel(GameVariants variant, string description, Func<GameSetup, Task> launch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(launch);
        if (variant is not (GameVariants.Numbers or GameVariants.Cipher))
        {
            throw new ArgumentException("A variant card plays Numbers or Cipher.", nameof(variant));
        }

        Variant = variant;
        Title = VariantRules.NameOf(variant);
        Description = description;
        Boards = [
            .. _boards.Select(board => new SetupChoiceViewModel(
                (int)board,
                BoardLabel(board),
                string.Create(CultureInfo.InvariantCulture, $"{Title} on the {GameViewModel.GetModeDisplayName(board)} board, {BoardLabel(board)}"),
                OnBoardChosen))
        ];
        Boards[0].SetSelectedQuietly(true);
        PlayCommand = new RelayCommand(() => _ = launch(Setup));
    }

    /// <summary>Gets the display variant the card plays.</summary>
    public GameVariants Variant { get; }

    /// <summary>Gets the card title: "Numbers" or "Cipher".</summary>
    public string Title { get; }

    /// <summary>Gets the one-line description.</summary>
    public string Description { get; }

    /// <summary>Gets a value indicating whether the card plays Numbers.</summary>
    public bool IsNumbers => Variant == GameVariants.Numbers;

    /// <summary>Gets a value indicating whether the card plays Cipher.</summary>
    public bool IsCipher => Variant == GameVariants.Cipher;

    /// <summary>Gets the board choices: 4 × 4, 5 × 5 and 6 × 6.</summary>
    public IReadOnlyList<SetupChoiceViewModel> Boards { get; }

    /// <summary>Gets the chosen board.</summary>
    public GameMode Board
    {
        get
        {
            return _board;
        }

        private set
        {
            if (SetProperty(ref _board, value))
            {
                OnPropertyChanged(nameof(Setup));
                OnPropertyChanged(nameof(RulesText));
                OnPropertyChanged(nameof(AutomationName));
            }
        }
    }

    /// <summary>Gets the setup the card starts: the variant on the chosen board under Tournament rules.</summary>
    public GameSetup Setup => GameSetup.Tournament(Board, Variant);

    /// <summary>Gets the chosen board's rules in one line, for example "3:00 timer · 3+ letters".</summary>
    public string RulesText => string.Create(
        CultureInfo.InvariantCulture,
        $"{SetupCardViewModel.FormatTimer(Setup.TimerDuration)} timer · {Setup.MinimumWordLength}+ letters");

    /// <summary>Gets the label of the card's Play button, for example "Play Cipher".</summary>
    public string ActionText => "Play " + Title;

    /// <summary>Gets the accessible name of the Play button: what it starts, in words.</summary>
    public string AutomationName => string.Create(
        CultureInfo.InvariantCulture,
        $"Play {Title} on the {GameViewModel.GetModeDisplayName(Board)} board under Tournament rules, ranked in the {Title} table");

    /// <summary>
    /// Gets a value indicating whether the player's last round was this variant on a fresh board.
    /// </summary>
    public bool IsLastPlayed
    {
        get => _isLastPlayed;
        internal set => SetProperty(ref _isLastPlayed, value);
    }

    /// <summary>Gets the command that starts the round.</summary>
    public ICommand PlayCommand { get; }

    /// <summary>
    /// Picks a board, as the player's chip would.
    /// </summary>
    /// <param name="board">The board.</param>
    internal void SelectBoard(GameMode board)
    {
        Board = board;
        foreach (SetupChoiceViewModel choice in Boards)
        {
            choice.SetSelectedQuietly(choice.Value == (int)board);
        }
    }

    private static string BoardLabel(GameMode board)
    {
        int size = GameModeConfig.ForMode(board).GridSize;
        return string.Create(CultureInfo.InvariantCulture, $"{size} × {size}");
    }

    private void OnBoardChosen(SetupChoiceViewModel choice) => SelectBoard((GameMode)choice.Value);
}
