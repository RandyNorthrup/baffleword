// <copyright file="CustomSetupViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the Custom setup screen, reached from the Play hub's Custom card: the player picks the board (4 × 4,
/// 5 × 5 or 6 × 6), a timer of 1 to 10 minutes or none, the shortest word that counts (3 to 5 letters, checked against
/// the board), whether hints are allowed, and the Numbers or Cipher variant. It starts from the last Custom rules the
/// player chose (<see cref="IGameSession.LoadLastSetupAsync(PlayStyle)"/>), and starting a round remembers the new ones.
/// </summary>
/// <remarks>
/// Numbers and Cipher are two toggles. Turning both on is refused with its reason (<see cref="VariantRules"/>), and the
/// round can't start until one is turned off.
/// </remarks>
public sealed class CustomSetupViewModel : ViewModelBase, IEscapeHandler
{
    /// <summary>The timer option value that means no timer.</summary>
    public const int NoTimer = 0;

    private static readonly GameMode[] _boards = [GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard];

    private readonly INavigationService _navigation;
    private readonly IGameSession _session;
    private readonly ILogger<CustomSetupViewModel> _logger;
    private readonly IErrorBanner? _errors;
    private GameMode _board;
    private int _timerMinutes;
    private int _minimumWordLength;
    private bool _hintsEnabled;
    private bool _numbersEnabled;
    private bool _cipherEnabled;
    private bool _isStarting;

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomSetupViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="session">The game session that keeps the last Custom rules and starts the round.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="errors">The error banner, which says when the round can't start.</param>
    public CustomSetupViewModel(INavigationService navigation, IGameSession session, ILogger<CustomSetupViewModel> logger, IErrorBanner? errors = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _errors = errors;

        Boards = [
            .. _boards.Select(board => new SetupChoiceViewModel(
                (int)board,
                BoardLabel(board),
                string.Create(CultureInfo.InvariantCulture, $"{GameViewModel.GetModeDisplayName(board)} board, {BoardLabel(board)}"),
                OnBoardChosen,
                GameViewModel.GetModeDisplayName(board)))
        ];
        Timers =
        [
            new SetupChoiceViewModel(NoTimer, "Off", "No timer", OnTimerChosen),
            .. CustomRules.TimerMinutes.Select(minutes => new SetupChoiceViewModel(
                minutes,
                minutes.ToString(CultureInfo.InvariantCulture),
                minutes == 1 ? "1-minute timer" : string.Create(CultureInfo.InvariantCulture, $"{minutes}-minute timer"),
                OnTimerChosen)),
        ];
        Lengths = [
            .. Enumerable.Range(CustomRules.ShortestMinimumWordLength, CustomRules.LongestMinimumWordLength - CustomRules.ShortestMinimumWordLength + 1)
                .Select(length => new SetupChoiceViewModel(
                    length,
                    string.Create(CultureInfo.InvariantCulture, $"{length}+"),
                    string.Create(CultureInfo.InvariantCulture, $"Words of {length} or more letters"),
                    OnLengthChosen))
        ];

        StartCommand = new RelayCommand(() => _ = StartAsync(), () => IsValid && !_isStarting);
        BackCommand = new RelayCommand(OnBack);
        Apply(CustomRules.DefaultSetup);
        LoadTask = LoadAsync();
    }

    /// <summary>
    /// Gets the board options.
    /// </summary>
    public IReadOnlyList<SetupChoiceViewModel> Boards { get; }

    /// <summary>
    /// Gets the timer options: no timer, then 1 to 10 minutes.
    /// </summary>
    public IReadOnlyList<SetupChoiceViewModel> Timers { get; }

    /// <summary>
    /// Gets the minimum word length options, 3 to 5; those the board cannot hold are disabled.
    /// </summary>
    public IReadOnlyList<SetupChoiceViewModel> Lengths { get; }

    /// <summary>
    /// Gets the chosen board.
    /// </summary>
    public GameMode Board
    {
        get => _board;
        private set => SetProperty(ref _board, value);
    }

    /// <summary>
    /// Gets the chosen timer in minutes, or <see cref="NoTimer"/>.
    /// </summary>
    public int TimerMinutes
    {
        get => _timerMinutes;
        private set => SetProperty(ref _timerMinutes, value);
    }

    /// <summary>
    /// Gets the chosen minimum word length.
    /// </summary>
    public int MinimumWordLength
    {
        get => _minimumWordLength;
        private set => SetProperty(ref _minimumWordLength, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether hints are allowed.
    /// </summary>
    public bool HintsEnabled
    {
        get
        {
            return _hintsEnabled;
        }

        set
        {
            if (SetProperty(ref _hintsEnabled, value))
            {
                RefreshSummary();
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the round shows its letters as numbers (the Numbers variant).
    /// </summary>
    public bool NumbersEnabled
    {
        get
        {
            return _numbersEnabled;
        }

        set
        {
            if (SetProperty(ref _numbersEnabled, value))
            {
                RefreshSummary();
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the round shows its letters as cipher symbols (the Cipher variant).
    /// </summary>
    public bool CipherEnabled
    {
        get
        {
            return _cipherEnabled;
        }

        set
        {
            if (SetProperty(ref _cipherEnabled, value))
            {
                RefreshSummary();
            }
        }
    }

    /// <summary>
    /// Gets the display variants turned on; both together are refused (<see cref="Problems"/>).
    /// </summary>
    public GameVariants Variants =>
        (NumbersEnabled ? GameVariants.Numbers : GameVariants.None) | (CipherEnabled ? GameVariants.Cipher : GameVariants.None);

    /// <summary>
    /// Gets the chosen timer, or <see langword="null"/> for no timer.
    /// </summary>
    public TimeSpan? TimerDuration => TimerMinutes == NoTimer ? null : TimeSpan.FromMinutes(TimerMinutes);

    /// <summary>
    /// Gets every reason the chosen rules are not allowed, the variant rules included; empty when they are.
    /// </summary>
    public IReadOnlyList<string> Problems => CustomRules.Validate(Board, TimerDuration, MinimumWordLength, Variants);

    /// <summary>
    /// Gets a value indicating whether the chosen rules make a valid Custom round.
    /// </summary>
    public bool IsValid => Problems.Count == 0;

    /// <summary>
    /// Gets the reasons the rules are not allowed, one per line; empty when they are.
    /// </summary>
    public string ValidationText => string.Join(Environment.NewLine, Problems);

    /// <summary>
    /// Gets the chosen rules in one line, for example "6 × 6 · 10:00 timer · words of 5+ letters · hints off · Cipher".
    /// </summary>
    public string SummaryText => DescribeRules(Board, TimerDuration, MinimumWordLength, HintsEnabled, Variants);

    /// <summary>
    /// Gets the setup the chosen rules make, or <see langword="null"/> while they are not valid.
    /// </summary>
    public GameSetup? Setup => IsValid ? GameSetup.Custom(Board, TimerDuration, MinimumWordLength, HintsEnabled, Variants) : null;

    /// <summary>
    /// Gets the command that starts a Custom round with the chosen rules.
    /// </summary>
    public ICommand StartCommand { get; }

    /// <summary>
    /// Gets the command that goes back to the Play hub.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>
    /// Gets the task that completes once the last Custom rules have been loaded.
    /// </summary>
    public Task LoadTask { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <summary>
    /// Describes Custom rules in one line, for example "6 × 6 · 10:00 timer · words of 5+ letters · hints off".
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timer">The timer, or <see langword="null"/> for none.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <param name="hintsEnabled">Whether hints are allowed.</param>
    /// <returns>The description.</returns>
    internal static string DescribeRules(GameMode board, TimeSpan? timer, int minimumWordLength, bool hintsEnabled)
    {
        string timerText = timer is null ? "no timer" : SetupCardViewModel.FormatTimer(timer) + " timer";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{BoardLabel(board)} · {timerText} · words of {minimumWordLength}+ letters · hints {(hintsEnabled ? "on" : "off")}");
    }

    /// <summary>
    /// Describes Custom rules and their display variants in one line, for example
    /// "6 × 6 · 10:00 timer · words of 5+ letters · hints off · Cipher". Both variants at once (which the rules refuse)
    /// read "Numbers + Cipher".
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timer">The timer, or <see langword="null"/> for none.</param>
    /// <param name="minimumWordLength">The minimum word length.</param>
    /// <param name="hintsEnabled">Whether hints are allowed.</param>
    /// <param name="variants">The display variants.</param>
    /// <returns>The description.</returns>
    internal static string DescribeRules(GameMode board, TimeSpan? timer, int minimumWordLength, bool hintsEnabled, GameVariants variants)
    {
        string rules = DescribeRules(board, timer, minimumWordLength, hintsEnabled);
        return VariantRules.DisplayVariantOf(variants) switch
        {
            VariantRules.DisplayVariants => rules + " · Numbers + Cipher",
            GameVariants.None => rules,
            GameVariants display => rules + " · " + VariantRules.NameOf(display),
        };
    }

    private static string BoardLabel(GameMode board)
    {
        int size = GameModeConfig.ForMode(board).GridSize;
        return string.Create(CultureInfo.InvariantCulture, $"{size} × {size}");
    }

    private static void Select(IEnumerable<SetupChoiceViewModel> group, int value)
    {
        foreach (SetupChoiceViewModel choice in group)
        {
            choice.SetSelectedQuietly(choice.Value == value);
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            GameSetup? last = await _session.LoadLastSetupAsync(PlayStyle.Custom).ConfigureAwait(true);
            if (last is { Style: PlayStyle.Custom } && CustomRules.Validate(last.Board, last.TimerDuration, last.MinimumWordLength).Count == 0)
            {
                Apply(last);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading the last Custom rules");
        }
    }

    private void Apply(GameSetup setup)
    {
        Board = setup.Board;
        TimerMinutes = setup.TimerDuration is { } timer ? (int)timer.TotalMinutes : NoTimer;
        MinimumWordLength = setup.MinimumWordLength;
        _hintsEnabled = setup.HintsEnabled;
        OnPropertyChanged(nameof(HintsEnabled));
        _numbersEnabled = setup.IsNumbers;
        _cipherEnabled = setup.IsCipher;
        OnPropertyChanged(nameof(NumbersEnabled));
        OnPropertyChanged(nameof(CipherEnabled));
        Select(Boards, (int)Board);
        Select(Timers, TimerMinutes);
        RefreshLengths();
        RefreshSummary();
    }

    private void OnBoardChosen(SetupChoiceViewModel choice)
    {
        Board = (GameMode)choice.Value;
        Select(Boards, choice.Value);
        RefreshLengths();
        RefreshSummary();
    }

    private void OnTimerChosen(SetupChoiceViewModel choice)
    {
        TimerMinutes = choice.Value;
        Select(Timers, choice.Value);
        RefreshSummary();
    }

    private void OnLengthChosen(SetupChoiceViewModel choice)
    {
        MinimumWordLength = choice.Value;
        Select(Lengths, choice.Value);
        RefreshSummary();
    }

    private void RefreshLengths()
    {
        // The board decides which lengths it can hold and which one is its official length.
        IReadOnlyList<int> allowed = CustomRules.MinimumWordLengths(Board);
        int official = GameModeConfig.ForMode(Board).MinWordLength;
        foreach (SetupChoiceViewModel length in Lengths)
        {
            length.IsEnabled = allowed.Contains(length.Value);
            length.Detail = length.Value == official ? "official" : string.Empty;
        }

        if (!allowed.Contains(MinimumWordLength))
        {
            MinimumWordLength = allowed.Contains(official) ? official : allowed[0];
        }

        Select(Lengths, MinimumWordLength);
    }

    private void RefreshSummary()
    {
        OnPropertyChanged(nameof(Variants));
        OnPropertyChanged(nameof(TimerDuration));
        OnPropertyChanged(nameof(Problems));
        OnPropertyChanged(nameof(IsValid));
        OnPropertyChanged(nameof(ValidationText));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(Setup));
        ((RelayCommand)StartCommand).RaiseCanExecuteChanged();
    }

    private async Task StartAsync()
    {
        // A double click must start one round, not two.
        if (_isStarting || Setup is not { } setup)
        {
            return;
        }

        _isStarting = true;
        ((RelayCommand)StartCommand).RaiseCanExecuteChanged();
        try
        {
            await _session.SelectAsync(setup).ConfigureAwait(true);
            _navigation.NavigateTo<GameViewModel>();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a Custom {Setup} round", setup);
            _errors?.Show(ErrorMessages.RoundStartFailed);
            _isStarting = false;
            ((RelayCommand)StartCommand).RaiseCanExecuteChanged();
        }
    }

    private void OnBack()
    {
        _navigation.NavigateTo<PlayViewModel>();
    }
}
