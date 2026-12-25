// <copyright file="HighScoresViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the high scores view: for each board, the Tournament table, the Seeded table (board codes, each score
/// with its code) and the Daily records (best Daily attempts, each with its date). The Tournament and Seeded tables
/// come in plain letters, Numbers and Cipher, each ranked apart; the Daily is always plain.
/// </summary>
public sealed class HighScoresViewModel : ViewModelBase, IEscapeHandler
{
    private const int MaxScores = 50;
    private const string ShortDateFormat = "MMM d, yyyy";

    private readonly IHighScoreService _highScoreService;
    private readonly IDailyService _daily;
    private readonly INavigationService _navigation;
    private readonly ILogger<HighScoresViewModel> _logger;
    private GameMode _selectedMode = GameMode.Standard;
    private HighScoreKind _selectedKind = HighScoreKind.Tournament;
    private GameVariants _selectedVariant = GameVariants.None;
    private int _loadGeneration;

    /// <summary>
    /// Initializes a new instance of the <see cref="HighScoresViewModel"/> class.
    /// </summary>
    /// <param name="highScoreService">The high score service.</param>
    /// <param name="daily">The Daily records.</param>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="logger">The logger instance.</param>
    public HighScoresViewModel(IHighScoreService highScoreService, IDailyService daily, INavigationService navigation, ILogger<HighScoresViewModel> logger)
    {
        _highScoreService = highScoreService ?? throw new ArgumentNullException(nameof(highScoreService));
        _daily = daily ?? throw new ArgumentNullException(nameof(daily));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        BackCommand = new RelayCommand(OnBack);
        OnlineCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<OnlineLobbyViewModel>());
        MathRecordsCommand = new RelayCommand(() => MathRecordsViewModel.Open(_navigation));
        ShowStandardCommand = new RelayCommand(() => _ = SelectModeAsync(GameMode.Standard));
        ShowBigBoardCommand = new RelayCommand(() => _ = SelectModeAsync(GameMode.BigBoard));
        ShowSuperBoardCommand = new RelayCommand(() => _ = SelectModeAsync(GameMode.SuperBoard));
        ShowTournamentCommand = new RelayCommand(() => _ = SelectKindAsync(HighScoreKind.Tournament));
        ShowSeededCommand = new RelayCommand(() => _ = SelectKindAsync(HighScoreKind.Seeded));
        ShowDailyCommand = new RelayCommand(() => _ = SelectKindAsync(HighScoreKind.Daily));
        ShowPlainCommand = new RelayCommand(() => _ = SelectVariantAsync(GameVariants.None));
        ShowNumbersCommand = new RelayCommand(() => _ = SelectVariantAsync(GameVariants.Numbers));
        ShowCipherCommand = new RelayCommand(() => _ = SelectVariantAsync(GameVariants.Cipher));
        Scores = [];
        LoadTask = LoadScoresAsync();
    }

    /// <summary>
    /// Gets the rows of the table shown, best first.
    /// </summary>
    public ObservableCollection<HighScoreRowViewModel> Scores { get; }

    /// <summary>
    /// Gets the task that completes when the table shown has loaded.
    /// </summary>
    public Task LoadTask { get; private set; }

    /// <summary>
    /// Gets the currently selected game mode for filtering.
    /// </summary>
    public GameMode SelectedMode
    {
        get
        {
            return _selectedMode;
        }

        private set
        {
            if (SetProperty(ref _selectedMode, value))
            {
                OnPropertyChanged(nameof(IsStandardSelected));
                OnPropertyChanged(nameof(IsBigBoardSelected));
                OnPropertyChanged(nameof(IsSuperBoardSelected));
            }
        }
    }

    /// <summary>
    /// Gets the table shown: Tournament, Seeded or Daily.
    /// </summary>
    public HighScoreKind SelectedKind
    {
        get
        {
            return _selectedKind;
        }

        private set
        {
            if (SetProperty(ref _selectedKind, value))
            {
                OnPropertyChanged(nameof(IsTournamentSelected));
                OnPropertyChanged(nameof(IsSeededSelected));
                OnPropertyChanged(nameof(IsDailySelected));
                OnPropertyChanged(nameof(ShowsVariantTabs));
                OnPropertyChanged(nameof(DetailHeader));
                OnPropertyChanged(nameof(DateHeader));
                OnPropertyChanged(nameof(TableNote));
                OnPropertyChanged(nameof(EmptyText));
            }
        }
    }

    /// <summary>
    /// Gets the display variant of the Tournament or Seeded table shown: plain letters (<see cref="GameVariants.None"/>),
    /// Numbers or Cipher. The Daily is always plain.
    /// </summary>
    public GameVariants SelectedVariant
    {
        get
        {
            return _selectedVariant;
        }

        private set
        {
            if (SetProperty(ref _selectedVariant, value))
            {
                OnPropertyChanged(nameof(IsPlainSelected));
                OnPropertyChanged(nameof(IsNumbersSelected));
                OnPropertyChanged(nameof(IsCipherSelected));
                OnPropertyChanged(nameof(TableNote));
                OnPropertyChanged(nameof(EmptyText));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the variant tabs show: for the Tournament and Seeded tables, not the Daily.
    /// </summary>
    public bool ShowsVariantTabs => _selectedKind != HighScoreKind.Daily;

    /// <summary>
    /// Gets a value indicating whether the plain-letters table is shown.
    /// </summary>
    public bool IsPlainSelected => _selectedVariant == GameVariants.None;

    /// <summary>
    /// Gets a value indicating whether the Numbers table is shown.
    /// </summary>
    public bool IsNumbersSelected => _selectedVariant == GameVariants.Numbers;

    /// <summary>
    /// Gets a value indicating whether the Cipher table is shown.
    /// </summary>
    public bool IsCipherSelected => _selectedVariant == GameVariants.Cipher;

    /// <summary>
    /// Gets a value indicating whether Standard mode is selected.
    /// </summary>
    public bool IsStandardSelected => _selectedMode == GameMode.Standard;

    /// <summary>
    /// Gets a value indicating whether Big Board mode is selected.
    /// </summary>
    public bool IsBigBoardSelected => _selectedMode == GameMode.BigBoard;

    /// <summary>
    /// Gets a value indicating whether Super Board mode is selected.
    /// </summary>
    public bool IsSuperBoardSelected => _selectedMode == GameMode.SuperBoard;

    /// <summary>
    /// Gets a value indicating whether the Tournament table is shown.
    /// </summary>
    public bool IsTournamentSelected => _selectedKind == HighScoreKind.Tournament;

    /// <summary>
    /// Gets a value indicating whether the Seeded table is shown.
    /// </summary>
    public bool IsSeededSelected => _selectedKind == HighScoreKind.Seeded;

    /// <summary>
    /// Gets a value indicating whether the Daily records are shown.
    /// </summary>
    public bool IsDailySelected => _selectedKind == HighScoreKind.Daily;

    /// <summary>
    /// Gets the heading of the detail column: the board code for the Seeded table, otherwise the longest word.
    /// </summary>
    public string DetailHeader => IsSeededSelected ? "Board Code" : "Longest Word";

    /// <summary>
    /// Gets the heading of the date column: the Daily's date for the Daily records, otherwise when it was set.
    /// </summary>
    public string DateHeader => IsDailySelected ? "Daily" : "Date";

    /// <summary>
    /// Gets one line on what the table holds.
    /// </summary>
    public string TableNote
    {
        get
        {
            string variant = VariantRules.NameOf(_selectedVariant);
            return (_selectedKind, variant.Length > 0) switch
            {
                (HighScoreKind.Daily, _) => "Your best Daily attempts: one per board each day.",
                (HighScoreKind.Seeded, false) => "Rounds played from a board code, ranked apart from fresh boards.",
                (HighScoreKind.Seeded, true) => variant + " rounds played from a board code, ranked apart from fresh boards.",
                (_, true) => variant + " rounds on a fresh board: official timers and word lengths, ranked apart.",
                _ => "Official timers and word lengths on a fresh board.",
            };
        }
    }

    /// <summary>
    /// Gets the message shown when the table is empty.
    /// </summary>
    public string EmptyText
    {
        get
        {
            string variant = VariantRules.NameOf(_selectedVariant);
            return (_selectedKind, variant.Length > 0) switch
            {
                (HighScoreKind.Daily, _) => "No Dailies yet. Today's boards are waiting on the Play hub.",
                (HighScoreKind.Seeded, false) => "No board-code rounds yet. Play a code from the Play hub.",
                (HighScoreKind.Seeded, true) => "No " + variant + " board-code rounds yet. Play a " + variant + " code from the Play hub.",
                (_, true) => "No " + variant + " scores yet. Play " + variant + " from the Play hub's Variants row.",
                _ => "No scores yet. Play a Tournament round to set one.",
            };
        }
    }

    /// <summary>
    /// Gets a value indicating whether the table shown is empty.
    /// </summary>
    public bool IsEmpty => Scores.Count == 0;

    /// <summary>
    /// Gets the command to go back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>Gets the command for math scores and statistics.</summary>
    public ICommand MathRecordsCommand { get; }

    /// <summary>Gets the opt-in online play screen.</summary>
    public ICommand OnlineCommand { get; }

    /// <summary>
    /// Gets the command to show Standard scores.
    /// </summary>
    public ICommand ShowStandardCommand { get; }

    /// <summary>
    /// Gets the command to show Big Board scores.
    /// </summary>
    public ICommand ShowBigBoardCommand { get; }

    /// <summary>
    /// Gets the command to show Super Board scores.
    /// </summary>
    public ICommand ShowSuperBoardCommand { get; }

    /// <summary>
    /// Gets the command to show the Tournament table.
    /// </summary>
    public ICommand ShowTournamentCommand { get; }

    /// <summary>
    /// Gets the command to show the Seeded table.
    /// </summary>
    public ICommand ShowSeededCommand { get; }

    /// <summary>
    /// Gets the command to show the Daily records.
    /// </summary>
    public ICommand ShowDailyCommand { get; }

    /// <summary>
    /// Gets the command to show the plain-letters tables.
    /// </summary>
    public ICommand ShowPlainCommand { get; }

    /// <summary>
    /// Gets the command to show the Numbers tables.
    /// </summary>
    public ICommand ShowNumbersCommand { get; }

    /// <summary>
    /// Gets the command to show the Cipher tables.
    /// </summary>
    public ICommand ShowCipherCommand { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    private static HighScoreRowViewModel Row(HighScoreEntry entry, bool seeded, GameVariants variant, int rank)
    {
        string detail = entry.LongestWord;
        if (seeded)
        {
            // A Numbers or Cipher code carries its variant, so the code shown replays the round as it was played.
            detail = entry.Seed is { } code && BoardSeed.TryParse(code, out BoardSeed seed) ? new BoardCode(entry.GameMode, seed, variant).Text : "—";
        }

        string date = DateTime.SpecifyKind(entry.AchievedAt, DateTimeKind.Utc).ToLocalTime().ToString(ShortDateFormat, CultureInfo.InvariantCulture);
        return new HighScoreRowViewModel(rank, entry.Score, entry.WordsFound, detail, Percent(entry.CompletionPercentage), date);
    }

    private static HighScoreRowViewModel Row(DailyResult result, int rank) => new(
        rank,
        result.Score,
        result.WordsFound,
        result.LongestWord,
        Percent(result.CompletionPercentage),
        result.Date.ToString(ShortDateFormat, CultureInfo.InvariantCulture));

    private static string Percent(double value) => value.ToString("F1", CultureInfo.InvariantCulture) + "%";

    private async Task SelectModeAsync(GameMode mode)
    {
        SelectedMode = mode;
        LoadTask = LoadScoresAsync();
        await LoadTask.ConfigureAwait(true);
    }

    private async Task SelectKindAsync(HighScoreKind kind)
    {
        SelectedKind = kind;
        LoadTask = LoadScoresAsync();
        await LoadTask.ConfigureAwait(true);
    }

    private async Task SelectVariantAsync(GameVariants variant)
    {
        SelectedVariant = variant;
        LoadTask = LoadScoresAsync();
        await LoadTask.ConfigureAwait(true);
    }

    private async Task LoadScoresAsync()
    {
        // A tab chosen while an earlier load is still running wins: the earlier result is dropped.
        int generation = ++_loadGeneration;
        GameMode board = _selectedMode;
        HighScoreKind kind = _selectedKind;
        GameVariants variant = _selectedVariant;
        try
        {
            List<HighScoreRowViewModel> rows = kind switch
            {
                HighScoreKind.Daily => [.. (await _daily.GetTopAsync(board, MaxScores).ConfigureAwait(true)).Select((result, index) => Row(result, index + 1))],
                HighScoreKind.Seeded => [.. (await _highScoreService.GetTopScoresAsync(HighScoreTable.Seeded(board, variant), MaxScores).ConfigureAwait(true)).Select((entry, index) => Row(entry, seeded: true, variant, index + 1))],
                _ => [.. (await _highScoreService.GetTopScoresAsync(HighScoreTable.Tournament(board, variant), MaxScores).ConfigureAwait(true)).Select((entry, index) => Row(entry, seeded: false, variant, index + 1))],
            };
            if (generation != _loadGeneration)
            {
                return;
            }

            Scores.Clear();
            foreach (HighScoreRowViewModel row in rows)
            {
                Scores.Add(row);
            }

            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading the {Kind} scores of {Board}", kind, board);
            if (generation == _loadGeneration)
            {
                // Never leave another table's rows under this table's headings.
                Scores.Clear();
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
