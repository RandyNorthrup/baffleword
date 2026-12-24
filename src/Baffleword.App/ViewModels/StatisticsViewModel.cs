// <copyright file="StatisticsViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the lifetime statistics view. Statistics are kept per setup, so the screen can show every play style
/// together or one style (Tournament, Casual, Custom or Daily), on every board or on one, and every display variant or
/// one (plain letters, Numbers or Cipher).
/// </summary>
public sealed class StatisticsViewModel : ViewModelBase, IEscapeHandler
{
    /// <summary>
    /// What the screen says when the statistics couldn't be read.
    /// </summary>
    public const string LoadFailedText = "Your stats couldn't be loaded. Try again later; nothing was lost.";

    private const string EmptyValueText = "—";
    private const int HoursPerDay = 24;

    private static readonly string[] _statisticPropertyNames =
    [
        nameof(HasPlayed),
        nameof(ShowEmptyState),
        nameof(RoundsPlayedText),
        nameof(TotalScoreText),
        nameof(AverageScoreText),
        nameof(HighestRoundScoreText),
        nameof(HighestRoundScoreLabel),
        nameof(TotalWordsFoundText),
        nameof(AverageWordsText),
        nameof(LongestWordText),
        nameof(BestCompletionText),
        nameof(TotalPlayTimeText),
        nameof(ScopeText),
        nameof(ScopeNote),
        nameof(HasScopeNote),
        nameof(EmptyStateText),
    ];

    private readonly IStatisticsService _statisticsService;
    private readonly INavigationService _navigation;
    private readonly ILogger<StatisticsViewModel> _logger;
    private GameStatistics _statistics = new();
    private bool _isLoading = true;
    private bool _loadFailed;
    private PlayStyle? _style;
    private GameMode? _board;
    private GameVariants? _variant;
    private int _loadGeneration;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatisticsViewModel"/> class.
    /// </summary>
    /// <param name="statisticsService">The statistics service.</param>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="logger">The logger instance.</param>
    public StatisticsViewModel(IStatisticsService statisticsService, INavigationService navigation, ILogger<StatisticsViewModel> logger)
    {
        _statisticsService = statisticsService ?? throw new ArgumentNullException(nameof(statisticsService));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        Styles =
        [
            new StatisticsFilterViewModel(null, "All Styles", OnStyleChosen) { IsSelected = true },
            new StatisticsFilterViewModel((int)PlayStyle.Tournament, "Tournament", OnStyleChosen),
            new StatisticsFilterViewModel((int)PlayStyle.Casual, "Casual", OnStyleChosen),
            new StatisticsFilterViewModel((int)PlayStyle.Custom, "Custom", OnStyleChosen),
            new StatisticsFilterViewModel((int)PlayStyle.Daily, "Daily", OnStyleChosen),
        ];
        Boards =
        [
            new StatisticsFilterViewModel(null, "All Boards", OnBoardChosen) { IsSelected = true },
            new StatisticsFilterViewModel((int)GameMode.Standard, GameViewModel.GetModeDisplayName(GameMode.Standard), OnBoardChosen),
            new StatisticsFilterViewModel((int)GameMode.BigBoard, GameViewModel.GetModeDisplayName(GameMode.BigBoard), OnBoardChosen),
            new StatisticsFilterViewModel((int)GameMode.SuperBoard, GameViewModel.GetModeDisplayName(GameMode.SuperBoard), OnBoardChosen),
        ];
        Variants =
        [
            new StatisticsFilterViewModel(null, "All Variants", OnVariantChosen) { IsSelected = true },
            new StatisticsFilterViewModel((int)GameVariants.None, "Plain", OnVariantChosen),
            new StatisticsFilterViewModel((int)GameVariants.Numbers, "Numbers", OnVariantChosen),
            new StatisticsFilterViewModel((int)GameVariants.Cipher, "Cipher", OnVariantChosen),
        ];
        BackCommand = new RelayCommand(OnBack);
        MathRecordsCommand = new RelayCommand(() => MathRecordsViewModel.Open(_navigation));
        PlayerProgressCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<PlayerJournalViewModel>());
        LoadTask = LoadStatisticsAsync();
    }

    /// <summary>
    /// Gets the task that completes when the statistics have finished loading (successfully or not).
    /// </summary>
    public Task LoadTask { get; private set; }

    /// <summary>
    /// Gets the play-style tabs: all styles, Tournament, Casual, Custom and Daily.
    /// </summary>
    public IReadOnlyList<StatisticsFilterViewModel> Styles { get; }

    /// <summary>
    /// Gets the board tabs: all boards, Standard, Big Board and Super Board.
    /// </summary>
    public IReadOnlyList<StatisticsFilterViewModel> Boards { get; }

    /// <summary>
    /// Gets the display-variant tabs: all variants, plain letters, Numbers and Cipher.
    /// </summary>
    public IReadOnlyList<StatisticsFilterViewModel> Variants { get; }

    /// <summary>
    /// Gets the chosen play style, or <see langword="null"/> for every style.
    /// </summary>
    public PlayStyle? Style => _style;

    /// <summary>
    /// Gets the chosen board, or <see langword="null"/> for every board.
    /// </summary>
    public GameMode? Board => _board;

    /// <summary>
    /// Gets the chosen display variant (<see cref="GameVariants.None"/> for plain letters), or <see langword="null"/> for
    /// every variant.
    /// </summary>
    public GameVariants? Variant => _variant;

    /// <summary>
    /// Gets what the figures cover, for example "Casual rounds on the Big Board", or with a variant chosen "Tournament
    /// rounds on every board, in Cipher".
    /// </summary>
    public string ScopeText
    {
        get
        {
            string rounds = _style is { } style ? GameViewModel.GetStyleDisplayName(style) + " rounds" : "Every play style";
            string boards = _board is { } board ? "on the " + GameViewModel.GetModeDisplayName(board) : "on every board";
            string variant = _variant switch
            {
                null => string.Empty,
                GameVariants.None => ", in plain letters",
                { } display => ", in " + VariantRules.NameOf(display),
            };
            return rounds + " " + boards + variant;
        }
    }

    /// <summary>
    /// Gets a note on the figures, or an empty string: with every style the highest score is the best ranked round,
    /// and Tournament rounds from before boards were tracked only count on every board.
    /// </summary>
    public string ScopeNote
    {
        get
        {
            if (_board is not null && _style is null or PlayStyle.Tournament)
            {
                return "Tournament rounds played before boards were tracked count under All Boards only.";
            }

            if (_style == PlayStyle.Daily)
            {
                return "Dailies played to the end of the timer. A Daily you quit keeps its score in the Daily records only, and Practice rounds count under All Styles.";
            }

            return _style is null ? "The highest score counts ranked rounds (Tournament and Daily): Casual, Custom and Practice are unranked." : string.Empty;
        }
    }

    /// <summary>
    /// Gets a value indicating whether there is a note on the figures.
    /// </summary>
    public bool HasScopeNote => ScopeNote.Length > 0;

    /// <summary>
    /// Gets the label of the highest-score tile: the best ranked round when every style is shown.
    /// </summary>
    public string HighestRoundScoreLabel => _style is null ? "Highest Ranked Score" : "Highest Round Score";

    /// <summary>
    /// Gets the message shown when nothing has been played in the chosen scope.
    /// </summary>
    public string EmptyStateText => _style is null && _board is null && _variant is null
        ? "Play a round to start tracking your stats."
        : "No rounds yet here. " + ScopeText + " will show once you've played some.";

    /// <summary>
    /// Gets a value indicating whether the statistics are still loading.
    /// </summary>
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether at least one round has been played.
    /// </summary>
    public bool HasPlayed => _statistics.TotalRoundsPlayed > 0;

    /// <summary>
    /// Gets a value indicating whether the statistics couldn't be read: the screen says so rather than claiming no round
    /// was ever played.
    /// </summary>
    public bool LoadFailed
    {
        get => _loadFailed;
        private set
        {
            if (SetProperty(ref _loadFailed, value))
            {
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the empty-state message should be shown.
    /// </summary>
    public bool ShowEmptyState => !IsLoading && !HasPlayed && !LoadFailed;

    /// <summary>
    /// Gets the number of rounds played, formatted for display.
    /// </summary>
    public string RoundsPlayedText => FormatCount(_statistics.TotalRoundsPlayed);

    /// <summary>
    /// Gets the lifetime total score, formatted for display.
    /// </summary>
    public string TotalScoreText => FormatCount(_statistics.TotalScore);

    /// <summary>
    /// Gets the average score per round with one decimal place (0.0 when no rounds have been played).
    /// </summary>
    public string AverageScoreText => FormatPerRoundAverage(_statistics.TotalScore);

    /// <summary>
    /// Gets the highest single-round score, formatted for display.
    /// </summary>
    public string HighestRoundScoreText => FormatCount(_statistics.HighestRoundScore);

    /// <summary>
    /// Gets the lifetime number of valid words found, formatted for display.
    /// </summary>
    public string TotalWordsFoundText => FormatCount(_statistics.TotalWordsFound);

    /// <summary>
    /// Gets the average number of words found per round with one decimal place (0.0 when no rounds have been played).
    /// </summary>
    public string AverageWordsText => FormatPerRoundAverage(_statistics.TotalWordsFound);

    /// <summary>
    /// Gets the longest word ever found, or an em dash when none has been found.
    /// </summary>
    public string LongestWordText => string.IsNullOrWhiteSpace(_statistics.LongestWordEver)
        ? EmptyValueText
        : _statistics.LongestWordEver;

    /// <summary>
    /// Gets the best board completion percentage with one decimal place and a percent sign.
    /// </summary>
    public string BestCompletionText => _statistics.BestCompletionPercentage.ToString("F1", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// Gets the total play time, formatted as "1h 05m 09s" (or "5m 09s" under an hour).
    /// </summary>
    public string TotalPlayTimeText => FormatPlayTime(_statistics.TotalPlayTime);

    /// <summary>
    /// Gets the command to go back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>Gets the command for math scores and statistics.</summary>
    public ICommand MathRecordsCommand { get; }

    /// <summary>Gets the action for player level and quests.</summary>
    public ICommand PlayerProgressCommand { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    private static string FormatCount(long value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static string FormatPlayTime(TimeSpan playTime)
    {
        TimeSpan clamped = playTime < TimeSpan.Zero ? TimeSpan.Zero : playTime;
        int hours = (clamped.Days * HoursPerDay) + clamped.Hours;

        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}h {clamped.Minutes:00}m {clamped.Seconds:00}s")
            : string.Create(CultureInfo.InvariantCulture, $"{clamped.Minutes}m {clamped.Seconds:00}s");
    }

    private string FormatPerRoundAverage(long total)
    {
        double average = _statistics.TotalRoundsPlayed > 0
            ? (double)total / _statistics.TotalRoundsPlayed
            : 0d;

        return average.ToString("F1", CultureInfo.InvariantCulture);
    }

    private async Task LoadStatisticsAsync()
    {
        // A tab chosen while an earlier load is still running wins: the earlier result is dropped.
        int generation = ++_loadGeneration;
        IsLoading = true;
        try
        {
            GameStatistics statistics;
            if (_variant is { } variant)
            {
                statistics = await _statisticsService.GetStatisticsAsync(_style, _board, variant).ConfigureAwait(true);
            }
            else
            {
                statistics = _style is null && _board is null
                    ? await _statisticsService.GetStatisticsAsync().ConfigureAwait(true)
                    : await _statisticsService.GetStatisticsAsync(_style, _board).ConfigureAwait(true);
            }

            if (generation != _loadGeneration)
            {
                return;
            }

            _statistics = statistics ?? new GameStatistics();
            LoadFailed = false;
            foreach (string propertyName in _statisticPropertyNames)
            {
                OnPropertyChanged(propertyName);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading statistics");
            if (generation == _loadGeneration)
            {
                _statistics = new GameStatistics();
                foreach (string propertyName in _statisticPropertyNames)
                {
                    OnPropertyChanged(propertyName);
                }

                LoadFailed = true;
            }
        }
        finally
        {
            if (generation == _loadGeneration)
            {
                IsLoading = false;
            }
        }
    }

    private void OnStyleChosen(StatisticsFilterViewModel filter)
    {
        _style = filter.Value is { } value ? (PlayStyle)value : null;
        Choose(Styles, filter);
    }

    private void OnBoardChosen(StatisticsFilterViewModel filter)
    {
        _board = filter.Value is { } value ? (GameMode)value : null;
        Choose(Boards, filter);
    }

    private void OnVariantChosen(StatisticsFilterViewModel filter)
    {
        _variant = filter.Value is { } value ? (GameVariants)value : null;
        Choose(Variants, filter);
    }

    private void Choose(IReadOnlyList<StatisticsFilterViewModel> tabs, StatisticsFilterViewModel chosen)
    {
        foreach (StatisticsFilterViewModel tab in tabs)
        {
            tab.IsSelected = ReferenceEquals(tab, chosen);
        }

        OnPropertyChanged(nameof(Style));
        OnPropertyChanged(nameof(Board));
        OnPropertyChanged(nameof(Variant));
        LoadTask = LoadStatisticsAsync();
    }

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
