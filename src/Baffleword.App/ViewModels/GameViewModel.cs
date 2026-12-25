// <copyright file="GameViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Threading;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Audio;
using Baffleword.Core.Daily;
using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Baffleword.Fx;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the game view -- manages round lifecycle and word submission. Each instance plays one round, with
/// the setup the game session holds when it is created (<see cref="IGameSession.CurrentSetup"/>).
/// </summary>
/// <remarks>
/// <para>
/// A timed round counts down and ends on its own. An untimed round (Casual, or Custom with no timer) hides the timer
/// and ends when the player confirms <see cref="FinishCommand"/>, or by itself a moment after a Casual board is
/// cleared. Casual rounds show the words left by length (<see cref="WordsLeft"/>).
/// </para>
/// <para>
/// A Daily round spends its attempt before its board is shown (<see cref="IDailyService.TryBeginAsync"/>); a Daily
/// already played never starts again, and the screen goes back to the Play hub. The score is saved as words are found,
/// quitting keeps the score so far, and a Daily played to the end of its timer moves the streak.
/// </para>
/// <para>
/// Rounds whose setup allows hints (Casual and Custom) offer <see cref="HintCommand"/>, which escalates per word
/// (<see cref="HintSession"/>). Every round can <see cref="RotateCommand"/> the board: tiles are shown a quarter turn
/// clockwise, but adjacency and selection keep using each tile's logical row and column.
/// </para>
/// <para>
/// A Numbers round shows every letter as its number (A = 1 to Z = 26), on the tiles and in the word being traced, and
/// lists found words in letters with their numbers beside them. A Cipher round shows each letter as a symbol of the
/// round's key until a found word reveals it everywhere on the board (<see cref="CipherBoard"/>): the tiles turn with
/// the reveal effect, the reveal sound plays and the key beside the board (<see cref="CipherKey"/>) fills in. Invalid
/// traces and hints never reveal a letter. Neither variant changes the rules, the timer or the scoring.
/// </para>
/// </remarks>
public sealed partial class GameViewModel : ViewModelBase, IDisposable, IPausesWhenInactive, IEscapeHandler, IFlushesOnExit
{
    private const int MinimumSubmittedTiles = 2;
    private const int TimerTickThresholdSeconds = 10;
    private const int TimerWarningThresholdSeconds = 5;
    private const int LongWordLength = 5;
    private const int EpicWordLength = 7;

    // A cleared Casual board ends by itself once its 2.8 s fanfare has played out (clock ticks of 100 ms), so neither
    // the round's end nor the results jingle cuts it off.
    private const int BoardClearedFinishTicks = 28;

    // Each hint tier past the first plays the chime a whole tone higher.
    private const float HintStepSemitones = 2f;
    private const int CelebrationWordLength = 8;

    // Cipher tiles: a one-letter tile's symbol is a little larger than its letter would be, a two-letter tile's two
    // symbols sit side by side, and a revealed letter keeps its symbol as a small corner mark.
    private const double SymbolScale = 1.25;
    private const double PairSymbolScale = 0.95;
    private const double MarkScale = 0.26;
    private const double PairMarkScale = 0.22;

    private readonly IGameEngine _gameEngine;
    private readonly INavigationService _navigation;
    private readonly IAchievementService _achievementService;
    private readonly IAchievementRepository _achievementRepository;
    private readonly IHighScoreService _highScoreService;
    private readonly IStatisticsService _statisticsService;
    private readonly IAudioManager _audioManager;
    private readonly Services.Online.OnlineService? _online;
    private readonly IGameSession _session;
    private readonly IToastService _toastService;
    private readonly IFxService _effects;
    private readonly IDailyService _daily;
    private readonly IHintService _hintService;
    private readonly IErrorBanner? _errors;
    private readonly ILogger<GameViewModel> _logger;
    private readonly Core.Arcade.IPlayerJournalStore? _playerJournal;
    private readonly DispatcherTimer _timer;
    private readonly List<TileViewModel> _selectedPath = [];
    private Task _roundWrite = Task.CompletedTask;

    private string _currentWord = string.Empty;
    private int _score;
    private TimeSpan _timeRemaining;
    private TimeSpan _timerDuration;
    private bool _isPaused;
    private bool _isAwaitingReady;
    private string _readyText = string.Empty;
    private Task? _ready;
    private bool _pauseAsItStarts;
    private string _lastSubmissionFeedback = string.Empty;
    private Services.Online.OnlineRound? _onlineRound;
    private GameRound? _currentRound;
    private HintSession? _hints;
    private bool _isDragging;
    private bool _disposed;
    private int _lastAnnouncedSecond = int.MaxValue;
    private string _modeName = string.Empty;
    private string _styleName = string.Empty;
    private bool _isTimed = true;
    private bool _hintsEnabled;
    private int _hintsUsed;
    private string _hintText = string.Empty;
    private WordsLeftViewModel? _wordsLeft;
    private bool _isConfirmingFinish;
    private int _boardClearedTicks;
    private int _quarterTurns;
    private int _rotationCount;
    private bool _isDaily;
    private GameVariants _displayVariant;
    private CipherBoard? _cipher;
    private CipherKeyViewModel? _cipherKey;
    private string _currentWordText = string.Empty;

    private bool _isTimerWarning;
    private int _boardRows = 4;
    private int _boardColumns = 4;
    private double _tileSize = 72;
    private Thickness _tileMarginThickness = new(4);
    private double _tileFontSize = 24;
    private double _boardStageSize = 328;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameViewModel"/> class.
    /// </summary>
    /// <param name="gameEngine">The game engine.</param>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="achievementService">The achievement service.</param>
    /// <param name="achievementRepository">The achievement repository.</param>
    /// <param name="highScoreService">The high score service.</param>
    /// <param name="statisticsService">The statistics service.</param>
    /// <param name="audioManager">The audio manager.</param>
    /// <param name="session">The game session whose current setup this round is played with.</param>
    /// <param name="toastService">The toast notification service.</param>
    /// <param name="effects">The effects service that receives the board's effect events.</param>
    /// <param name="daily">The Daily records: a Daily round spends its attempt and records its result there.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="hintService">The hint service for rounds that allow hints; the deterministic <see cref="HintService"/> by default.</param>
    /// <param name="errors">The error banner, which says when a round can't start.</param>
    /// <param name="playerJournal">Local experience and quest progress.</param>
    /// <param name="online">Optional signed-in competitive game service.</param>
    public GameViewModel(
        IGameEngine gameEngine,
        INavigationService navigation,
        IAchievementService achievementService,
        IAchievementRepository achievementRepository,
        IHighScoreService highScoreService,
        IStatisticsService statisticsService,
        IAudioManager audioManager,
        IGameSession session,
        IToastService toastService,
        IFxService effects,
        IDailyService daily,
        ILogger<GameViewModel> logger,
        IHintService? hintService = null,
        IErrorBanner? errors = null,
        Core.Arcade.IPlayerJournalStore? playerJournal = null,
        Services.Online.OnlineService? online = null)
    {
        _online = online;
        SubmitOnlineCommand = new RelayCommand(() => _ = SubmitOnlineAsync());
        OpponentActionCommand = RelayCommand.WithText(action => _ = ManageOpponentAsync(action));
        QuickChatCommand = RelayCommand.WithText(phrase => _ = SendQuickAsync(phrase));
        _playerJournal = playerJournal;
        _gameEngine = gameEngine ?? throw new ArgumentNullException(nameof(gameEngine));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _achievementService = achievementService ?? throw new ArgumentNullException(nameof(achievementService));
        _achievementRepository = achievementRepository ?? throw new ArgumentNullException(nameof(achievementRepository));
        _highScoreService = highScoreService ?? throw new ArgumentNullException(nameof(highScoreService));
        _statisticsService = statisticsService ?? throw new ArgumentNullException(nameof(statisticsService));
        _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _daily = daily ?? throw new ArgumentNullException(nameof(daily));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _hintService = hintService ?? new HintService();
        _errors = errors;

        PauseCommand = new RelayCommand(OnPause, CanPause);
        ReadyCommand = new RelayCommand(() => _ = StartFromReadyAsync(), () => IsAwaitingReady);
        LeaveReadyCommand = new RelayCommand(() => _ = LeaveReadyAsync(), () => IsAwaitingReady);
        ResumeCommand = new RelayCommand(OnResume, () => IsPaused);
        QuitCommand = new RelayCommand(OnQuit);
        SettingsCommand = new RelayCommand(OnSettings, () => IsPaused);
        HintCommand = new RelayCommand(OnHint, CanHint);
        RotateCommand = new RelayCommand(OnRotate, CanAct);
        FinishCommand = new RelayCommand(OnFinish, CanFinish);
        ConfirmFinishCommand = new RelayCommand(() => _ = ConfirmFinishAsync(), () => IsConfirmingFinish);
        CancelFinishCommand = new RelayCommand(OnCancelFinish, () => IsConfirmingFinish);
        FoundWords.CollectionChanged += (_, _) => RefreshGroupedFoundWords();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += OnTimerTick;

        Initialization = StartFirstRoundAsync();
    }

    /// <summary>
    /// Gets or sets the current word being typed.
    /// </summary>
    public string CurrentWord
    {
        get
        {
            return _currentWord;
        }

        set
        {
            if (SetProperty(ref _currentWord, value))
            {
                RaiseCommandStatesChanged();
            }
        }
    }

    /// <summary>
    /// Gets the current score.
    /// </summary>
    public int Score
    {
        get => _score;
        private set => SetProperty(ref _score, value);
    }

    /// <summary>
    /// Gets the time remaining; zero for an untimed round.
    /// </summary>
    public TimeSpan TimeRemaining
    {
        get
        {
            return _timeRemaining;
        }

        private set
        {
            if (SetProperty(ref _timeRemaining, value))
            {
                IsTimerWarning = IsTimed && value.TotalSeconds <= TimerWarningThresholdSeconds && value > TimeSpan.Zero;
                OnPropertyChanged(nameof(TimeRemainingText));
                OnPropertyChanged(nameof(TimeProgress));
            }
        }
    }

    /// <summary>
    /// Gets the formatted time remaining.
    /// </summary>
    public string TimeRemainingText => $"{(int)TimeRemaining.TotalMinutes}:{TimeRemaining.Seconds:00}";

    /// <summary>Gets a value indicating whether this round is running on a server clock.</summary>
    public bool IsOnlineRound => _onlineRound is not null;

    /// <summary>
    /// Gets a value indicating whether the timer is in warning state (last 5 seconds).
    /// </summary>
    public bool IsTimerWarning
    {
        get => _isTimerWarning;
        private set => SetProperty(ref _isTimerWarning, value);
    }

    /// <summary>
    /// Gets the timer duration for progress calculation; zero for an untimed round.
    /// </summary>
    public TimeSpan TimerDuration
    {
        get
        {
            return _timerDuration;
        }

        private set
        {
            if (SetProperty(ref _timerDuration, value))
            {
                OnPropertyChanged(nameof(TimeProgress));
            }
        }
    }

    /// <summary>
    /// Gets the fraction of the round timer still remaining, from 1 at the start down to 0.
    /// </summary>
    public double TimeProgress =>
        TimerDuration > TimeSpan.Zero ? Math.Clamp(TimeRemaining / TimerDuration, 0.0, 1.0) : 0.0;

    /// <summary>
    /// Gets a value indicating whether the round has a timer. The HUD shows the timer and its progress bar only then.
    /// </summary>
    public bool IsTimed
    {
        get
        {
            return _isTimed;
        }

        private set
        {
            if (SetProperty(ref _isTimed, value))
            {
                OnPropertyChanged(nameof(IsUntimed));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the round is untimed: it ends when the player finishes it.
    /// </summary>
    public bool IsUntimed => !IsTimed;

    /// <summary>
    /// Gets the display name of the current round's game mode.
    /// </summary>
    public string ModeName
    {
        get => _modeName;
        private set => SetProperty(ref _modeName, value);
    }

    /// <summary>
    /// Gets the display name of the current round's play style, for example "Casual".
    /// </summary>
    public string StyleName
    {
        get => _styleName;
        private set => SetProperty(ref _styleName, value);
    }

    /// <summary>
    /// Gets a value indicating whether a Daily waits on Ready?: its board hidden and its one try unspent until Start,
    /// which spends the try and starts the clock (Tournament and the other styles start at once).
    /// </summary>
    public bool IsAwaitingReady
    {
        get
        {
            return _isAwaitingReady;
        }

        private set
        {
            if (SetProperty(ref _isAwaitingReady, value))
            {
                OnPropertyChanged(nameof(IsOverlayOpen));
                ((RelayCommand)ReadyCommand).RaiseCanExecuteChanged();
                ((RelayCommand)LeaveReadyCommand).RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>
    /// Gets what Ready? says: which Daily, its one try and when its clock starts.
    /// </summary>
    public string ReadyText
    {
        get => _readyText;
        private set => SetProperty(ref _readyText, value);
    }

    /// <summary>
    /// Gets the command that answers Ready?: it spends the Daily's try, shows the board and starts the clock.
    /// </summary>
    public ICommand ReadyCommand { get; }

    /// <summary>
    /// Gets the command that leaves Ready? for the Play hub, the try unspent.
    /// </summary>
    public ICommand LeaveReadyCommand { get; }

    /// <summary>
    /// Gets a value indicating whether the round is a Daily: quitting it uses up the day's attempt, and the pause menu
    /// says so.
    /// </summary>
    public bool IsDaily
    {
        get => _isDaily;
        private set => SetProperty(ref _isDaily, value);
    }

    /// <summary>
    /// Gets how the round shows its letters: <see cref="GameVariants.Numbers"/>, <see cref="GameVariants.Cipher"/>, or
    /// <see cref="GameVariants.None"/> for plain letters.
    /// </summary>
    public GameVariants DisplayVariant
    {
        get
        {
            return _displayVariant;
        }

        private set
        {
            if (SetProperty(ref _displayVariant, value))
            {
                OnPropertyChanged(nameof(IsNumbers));
                OnPropertyChanged(nameof(IsCipher));
                OnPropertyChanged(nameof(ShowsWordText));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the round shows letters as numbers (A = 1 to Z = 26).
    /// </summary>
    public bool IsNumbers => DisplayVariant == GameVariants.Numbers;

    /// <summary>
    /// Gets a value indicating whether the round shows letters as cipher symbols, revealed as words are found.
    /// </summary>
    public bool IsCipher => DisplayVariant == GameVariants.Cipher;

    /// <summary>
    /// Gets the word being traced as the tiles show it: the letters, or in a Numbers round each tile's numbers
    /// (<c>20·8 5 14</c>). Empty in a Cipher round, which shows <see cref="CurrentWordTokens"/> instead.
    /// </summary>
    public string CurrentWordText
    {
        get => _currentWordText;
        private set => SetProperty(ref _currentWordText, value);
    }

    /// <summary>
    /// Gets a value indicating whether the word being traced is shown as text (every round but Cipher).
    /// </summary>
    public bool ShowsWordText => !IsCipher;

    /// <summary>
    /// Gets the word being traced in a Cipher round: revealed letters as text and hidden letters as their symbols.
    /// </summary>
    public ObservableCollection<WordTokenViewModel> CurrentWordTokens { get; } = [];

    /// <summary>
    /// Gets the Cipher key beside the board, or <see langword="null"/> outside a Cipher round.
    /// </summary>
    public CipherKeyViewModel? CipherKey
    {
        get
        {
            return _cipherKey;
        }

        private set
        {
            if (SetProperty(ref _cipherKey, value))
            {
                OnPropertyChanged(nameof(ShowsCipherKey));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the HUD shows the Cipher key (Cipher rounds).
    /// </summary>
    public bool ShowsCipherKey => CipherKey is not null;

    /// <summary>
    /// Gets the untimed HUD's center count: "12 / 47" when the board's words are known, otherwise the words found.
    /// </summary>
    public string FoundCountText => WordsLeft?.CountText ?? FoundWords.Count.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the Casual words-left panel, or <see langword="null"/> outside Casual.
    /// </summary>
    public WordsLeftViewModel? WordsLeft
    {
        get
        {
            return _wordsLeft;
        }

        private set
        {
            if (SetProperty(ref _wordsLeft, value))
            {
                OnPropertyChanged(nameof(ShowsWordsLeft));
                OnPropertyChanged(nameof(FoundCountText));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the HUD shows the words-left panel (Casual rounds).
    /// </summary>
    public bool ShowsWordsLeft => WordsLeft is not null;

    /// <summary>
    /// Gets a value indicating whether the round allows hints (Casual and Custom with hints on).
    /// </summary>
    public bool HintsEnabled
    {
        get => _hintsEnabled;
        private set => SetProperty(ref _hintsEnabled, value);
    }

    /// <summary>
    /// Gets the number of hints used this round.
    /// </summary>
    public int HintsUsed
    {
        get
        {
            return _hintsUsed;
        }

        private set
        {
            if (SetProperty(ref _hintsUsed, value))
            {
                OnPropertyChanged(nameof(HasUsedHints));
                OnPropertyChanged(nameof(HintsUsedText));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a hint has been used this round.
    /// </summary>
    public bool HasUsedHints => HintsUsed > 0;

    /// <summary>
    /// Gets the hint count for the HUD, for example "2 used".
    /// </summary>
    public string HintsUsedText => string.Create(CultureInfo.InvariantCulture, $"{HintsUsed} used");

    /// <summary>
    /// Gets what the current hint says, for example "6 letters, starting here"; empty when no hint is showing.
    /// </summary>
    public string HintText
    {
        get
        {
            return _hintText;
        }

        private set
        {
            if (SetProperty(ref _hintText, value))
            {
                OnPropertyChanged(nameof(IsHintShowing));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a hint is showing.
    /// </summary>
    public bool IsHintShowing => HintText.Length > 0;

    /// <summary>
    /// Gets the current hint, or <see langword="null"/> when none is showing.
    /// </summary>
    public Hint? CurrentHint => _hints?.Current;

    /// <summary>
    /// Gets the board's clockwise quarter turns, from 0 to 3. Tiles are shown turned; their logical row and column, and
    /// so their adjacency, never change.
    /// </summary>
    public int QuarterTurns
    {
        get => _quarterTurns;
        private set => SetProperty(ref _quarterTurns, value);
    }

    /// <summary>
    /// Gets the number of quarter turns the board has made this round; the board view animates each new one.
    /// </summary>
    public int RotationCount
    {
        get => _rotationCount;
        private set => SetProperty(ref _rotationCount, value);
    }

    /// <summary>
    /// Gets a value indicating whether the game is paused.
    /// </summary>
    public bool IsPaused
    {
        get
        {
            return _isPaused;
        }

        private set
        {
            if (SetProperty(ref _isPaused, value))
            {
                OnPropertyChanged(nameof(IsOverlayOpen));
                RaiseCommandStatesChanged();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the finish confirmation is open; the round is held while it is.
    /// </summary>
    public bool IsConfirmingFinish
    {
        get
        {
            return _isConfirmingFinish;
        }

        private set
        {
            if (SetProperty(ref _isConfirmingFinish, value))
            {
                OnPropertyChanged(nameof(IsOverlayOpen));
                OnPropertyChanged(nameof(FinishPromptText));
                RaiseCommandStatesChanged();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a modal overlay (pause or finish) covers the board, which then blurs.
    /// </summary>
    public bool IsOverlayOpen => IsPaused || IsConfirmingFinish || IsAwaitingReady;

    /// <summary>
    /// Gets the finish confirmation's message, which says how far the player got.
    /// </summary>
    public string FinishPromptText
    {
        get
        {
            const string Ending = " Finishing ends the round and shows your results.";
            if (WordsLeft is { } left)
            {
                return string.Create(CultureInfo.InvariantCulture, $"You've found {left.FoundCount} of {left.TotalCount} words.") + Ending;
            }

            string words = FoundWords.Count == 1 ? "word" : "words";
            return string.Create(CultureInfo.InvariantCulture, $"You've found {FoundWords.Count} {words}.") + Ending;
        }
    }

    /// <summary>
    /// Gets the last submission feedback message.
    /// </summary>
    public string LastSubmissionFeedback
    {
        get => _lastSubmissionFeedback;
        private set => SetProperty(ref _lastSubmissionFeedback, value);
    }

    /// <summary>
    /// Gets the collection of found words.
    /// </summary>
    public ObservableCollection<WordResult> FoundWords { get; } = [];

    /// <summary>
    /// Gets the found words grouped by length.
    /// </summary>
    public ObservableCollection<FoundWordGroup> GroupedFoundWords { get; } = [];

    /// <summary>
    /// Gets the flat collection of tiles for the board, in logical row-major order.
    /// </summary>
    public ObservableCollection<TileViewModel> Tiles { get; } = [];

    /// <summary>
    /// Gets a value indicating whether a drag selection is in progress.
    /// </summary>
    public bool IsDragging
    {
        get => _isDragging;
        private set => SetProperty(ref _isDragging, value);
    }

    /// <summary>
    /// Gets the number of board rows.
    /// </summary>
    public int BoardRows
    {
        get => _boardRows;
        private set => SetProperty(ref _boardRows, value);
    }

    /// <summary>
    /// Gets the number of board columns.
    /// </summary>
    public int BoardColumns
    {
        get => _boardColumns;
        private set => SetProperty(ref _boardColumns, value);
    }

    /// <summary>
    /// Gets the tile size in pixels.
    /// </summary>
    public double TileSize
    {
        get => _tileSize;
        private set => SetProperty(ref _tileSize, value);
    }

    /// <summary>
    /// Gets the margin around each tile.
    /// </summary>
    public Thickness TileMarginThickness
    {
        get => _tileMarginThickness;
        private set => SetProperty(ref _tileMarginThickness, value);
    }

    /// <summary>
    /// Gets the tile font size.
    /// </summary>
    public double TileFontSize
    {
        get => _tileFontSize;
        private set => SetProperty(ref _tileFontSize, value);
    }

    /// <summary>
    /// Gets the board stage's designed edge: the tiles in their cells at a board scale of 1. The view draws the stage at
    /// the board scale its layout allows (<see cref="Controls.BoardSizing"/>).
    /// </summary>
    public double BoardStageSize
    {
        get => _boardStageSize;
        private set => SetProperty(ref _boardStageSize, value);
    }

    /// <summary>
    /// Gets the command to pause the game.
    /// </summary>
    public ICommand PauseCommand { get; }

    /// <summary>
    /// Gets the command to resume the game.
    /// </summary>
    public ICommand ResumeCommand { get; }

    /// <summary>
    /// Gets the command to quit to menu.
    /// </summary>
    public ICommand QuitCommand { get; }

    /// <summary>
    /// Gets the command to open settings.
    /// </summary>
    public ICommand SettingsCommand { get; }

    /// <summary>
    /// Gets the command that asks for a hint (rounds that allow hints only).
    /// </summary>
    public ICommand HintCommand { get; }

    /// <summary>
    /// Gets the command that turns the board a quarter turn clockwise (every play style).
    /// </summary>
    public ICommand RotateCommand { get; }

    /// <summary>
    /// Gets the command that asks to finish an untimed round; it opens a confirmation.
    /// </summary>
    public ICommand FinishCommand { get; }

    /// <summary>
    /// Gets the command that confirms finishing the round.
    /// </summary>
    public ICommand ConfirmFinishCommand { get; }

    /// <summary>
    /// Gets the command that closes the finish confirmation and carries on playing.
    /// </summary>
    public ICommand CancelFinishCommand { get; }

    /// <summary>
    /// Gets a value indicating whether the round clock timer is running.
    /// </summary>
    internal bool IsClockRunning => _timer.IsEnabled;

    /// <summary>
    /// Gets the round's Cipher puzzle, or <see langword="null"/> outside a Cipher round.
    /// </summary>
    internal CipherBoard? Cipher => _cipher;

    /// <summary>
    /// Gets the task that completes once the round has started, or once a failed start has returned to the menu.
    /// </summary>
    internal Task Initialization { get; }

    /// <summary>
    /// Pauses a round with a clock (Tournament, the Daily, timed Custom) when the window deactivates or is minimized, as
    /// the Pause button does but without its sound; Casual and untimed Custom keep their own clock, and a round already
    /// paused, held by the Finish prompt or not in play is left alone. A Daily whose try is being spent after Start, its
    /// round not playing yet, starts paused.
    /// </summary>
    /// <returns><see langword="true"/> when the round paused, or will pause as it starts.</returns>
    public bool PauseWhenInactive()
    {
        if (_ready is { IsCompleted: false })
        {
            _pauseAsItStarts = true;
            return true;
        }

        if (!IsTimed || !CanPause())
        {
            return false;
        }

        Pause(playSound: false);
        return true;
    }

    /// <summary>
    /// The window is active again: a pause asked for while a Daily's try was being spent, before its round played, is
    /// dropped, so the round starts playing in front of the player. A round already paused stays paused until Resume.
    /// </summary>
    public void WindowActivated() => _pauseAsItStarts = false;

    /// <summary>
    /// Answers Escape: Keep Playing on the Finish prompt, Resume from the pause, otherwise Pause. It never ends the round.
    /// </summary>
    /// <returns><see langword="true"/> when the round did one of them.</returns>
    public bool HandleEscape()
    {
        if (IsAwaitingReady)
        {
            _ = LeaveReadyAsync();
            return true;
        }

        if (IsConfirmingFinish)
        {
            OnCancelFinish();
            return true;
        }

        if (IsPaused)
        {
            OnResume();
            return true;
        }

        if (CanPause())
        {
            OnPause();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Begins a drag selection starting from the given tile.
    /// </summary>
    /// <param name="tile">The tile where the drag started.</param>
    public void BeginDragSelection(TileViewModel tile)
    {
        if (_currentRound == null || IsPaused || IsConfirmingFinish || tile is null || tile.IsBlocked)
        {
            return;
        }

        ClearSelection();
        IsDragging = true;
        AddTileToPath(tile);
    }

    /// <summary>
    /// Extends the drag selection to include the given tile if it is adjacent (by logical position).
    /// </summary>
    /// <param name="tile">The tile being dragged over.</param>
    public void ExtendDragSelection(TileViewModel tile)
    {
        if (!IsDragging || tile is null || _currentRound == null || IsPaused || IsConfirmingFinish || tile.IsBlocked)
        {
            return;
        }

        if (tile.IsSelected)
        {
            // Allow backtracking: if the tile is the second-to-last in path, pop the last one
            if (_selectedPath.Count >= 2 && _selectedPath[^2] == tile)
            {
                TileViewModel removed = _selectedPath[^1];
                removed.IsSelected = false;
                removed.SelectionOrder = 0;
                _selectedPath.RemoveAt(_selectedPath.Count - 1);
                UpdateCurrentWordFromPath();
                _effects.PathUpdated(PathTileIndices());
            }

            return;
        }

        TileViewModel last = _selectedPath[^1];
        if (last.IsAdjacentTo(tile))
        {
            AddTileToPath(tile);
        }
    }

    /// <summary>Cancels an interrupted or keyboard-cleared trace without submitting it.</summary>
    public void CancelTrace()
    {
        IsDragging = false;
        ClearSelection();
    }

    /// <summary>
    /// Ends the drag selection and submits the selected word.
    /// </summary>
    public void EndDragSelection()
    {
        if (!IsDragging)
        {
            return;
        }

        IsDragging = false;

        // A single tile is never a word, so releasing it just clears the selection.
        if (_selectedPath.Count >= MinimumSubmittedTiles && _currentRound?.State == GameRoundState.Playing && !IsPaused && !IsConfirmingFinish)
        {
            string word = string.Concat(_selectedPath.Select(t => t.Letter));
            if (!string.IsNullOrWhiteSpace(word))
            {
                SubmitDraggedWord(word, PathTileIndices());
            }
        }

        // Releasing fades the trail out (after an accepted or rejected word has tinted it).
        ClearSelection();
    }

    /// <summary>
    /// Publishes where each tile is drawn, in the board effect layers' coordinates, so effect events raised by tile
    /// index land on the right tiles. The view calls this after layout and whenever the board moves, resizes or turns.
    /// </summary>
    /// <param name="layout">The tile rectangles, in logical row-major tile order.</param>
    public void UpdateBoardLayout(FxBoardLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _effects.SetBoardLayout(layout);
    }

    /// <inheritdoc/>
    public Task FlushForExitAsync()
    {
        _timer.Stop();
        return _roundWrite;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopMatchFeed();
        _timer.Stop();
        _timer.Tick -= OnTimerTick;

        // Closing the game in the middle of a Daily is quitting it: the attempt stays spent with the score so far.
        if (_currentRound is { State: not GameRoundState.Ended } round && round.Setup.Style == PlayStyle.Daily)
        {
            _currentRound = null;
            RecordDailyQuit(round);
        }
    }

    /// <summary>
    /// Gets the display name for a game mode.
    /// </summary>
    /// <param name="mode">The game mode.</param>
    /// <returns>The human-readable mode name.</returns>
    internal static string GetModeDisplayName(GameMode mode)
    {
        return mode switch
        {
            GameMode.Standard => "Standard",
            GameMode.BigBoard => "Big Board",
            GameMode.SuperBoard => "Super Board",
            _ => mode.ToString(),
        };
    }

    /// <summary>
    /// Gets the display name for a play style.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns>The human-readable style name.</returns>
    internal static string GetStyleDisplayName(PlayStyle style) => style switch
    {
        PlayStyle.Tournament => "Tournament",
        PlayStyle.Casual => "Casual",
        PlayStyle.Custom => "Custom",
        PlayStyle.Daily => "Daily",
        PlayStyle.Arcade => "Arcade",
        PlayStyle.Practice => "Practice",
        _ => style.ToString(),
    };

    /// <summary>
    /// Gets the name a setup is shown under: its play style's name, or "Seeded" for a Tournament round played from a
    /// board code, which is ranked in a table of its own; then its display variant, if any, for example
    /// "Tournament · Cipher" or "Custom · Numbers".
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <returns>The human-readable name.</returns>
    internal static string GetSetupDisplayName(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        string style = setup is { Style: PlayStyle.Tournament, IsSeeded: true } ? "Seeded" : GetStyleDisplayName(setup.Style);
        string variant = VariantRules.NameOf(setup.Variants);
        return variant.Length == 0 ? style : style + " · " + variant;
    }

    /// <summary>
    /// Gets the confirmation sound for a valid word: bigger for longer words.
    /// </summary>
    /// <param name="wordLength">The number of letters.</param>
    /// <returns><see cref="SoundEffect.WordValid"/> for 3-4 letters, <see cref="SoundEffect.WordValidLong"/> for 5-6,
    /// and <see cref="SoundEffect.WordValidEpic"/> for 7 or more.</returns>
    internal static SoundEffect ValidWordSound(int wordLength) => wordLength switch
    {
        >= EpicWordLength => SoundEffect.WordValidEpic,
        >= LongWordLength => SoundEffect.WordValidLong,
        _ => SoundEffect.WordValid,
    };

    /// <summary>
    /// Gets the sound a hint plays: the hint chime, a whole tone higher for each tier past the first (the start tile at
    /// its own pitch, the opening 2 semitones up, the full ghost trail 4 up), so each press sounds like a step further.
    /// </summary>
    /// <param name="tier">The hint's tier.</param>
    /// <returns>The sound effect and how it is pitched.</returns>
    internal static (SoundEffect Effect, SoundPlayOptions Options) HintSound(HintTier tier) => tier switch
    {
        HintTier.Opening => (SoundEffect.HintChime, new SoundPlayOptions(PitchSemitones: HintStepSemitones)),
        HintTier.FullPath => (SoundEffect.HintChime, new SoundPlayOptions(PitchSemitones: 2 * HintStepSemitones)),
        _ => (SoundEffect.HintChime, SoundPlayOptions.None),
    };

    /// <summary>
    /// Answers a Daily's Ready?: spends its try, shows the board and starts the clock. Pressing again changes nothing.
    /// </summary>
    /// <returns>A task that completes once the round has started, or the screen has left.</returns>
    internal Task StartFromReadyAsync() => _ready ??= StartReadyDailyAsync();

    /// <summary>
    /// Advances the HUD clock from the round's active play time, plays countdown sounds once per
    /// whole second, and ends the round when no time remains. An untimed round never runs out of time; a cleared Casual
    /// board ends a moment after its celebration starts.
    /// </summary>
    /// <returns>A task that completes when the tick (including any round end) is processed.</returns>
    internal async Task OnClockTickAsync()
    {
        if (!_disposed && _onlineRound is { } ranked && _currentRound is not null && ranked.Remaining == TimeSpan.Zero)
        {
            if (IsPaused)
            {
                OnResume();
            }

            await EndRoundAsync(SoundEffect.RoundEnd).ConfigureAwait(true);
            return;
        }

        if (_disposed || IsPaused || IsConfirmingFinish || _currentRound is null || _currentRound.State != GameRoundState.Playing)
        {
            return;
        }

        if (_boardClearedTicks > 0)
        {
            _boardClearedTicks--;
            if (_boardClearedTicks == 0)
            {
                // The board-cleared fanfare was the round's ending sound: nothing more plays over it.
                await EndRoundAsync(endSound: null).ConfigureAwait(true);
            }

            return;
        }

        if (_currentRound.TimeRemaining is not { } remaining)
        {
            return;
        }

        remaining = _onlineRound?.Remaining ?? remaining;
        TimeRemaining = remaining;
        if (remaining <= TimeSpan.Zero)
        {
            await EndRoundAsync(SoundEffect.RoundEnd).ConfigureAwait(true);
            return;
        }

        AnnounceCountdown(remaining);
    }

    // A found word's points: "+1 pt!" for one, "+3 pts!" otherwise.
    private static string PointsText(int points) =>
        string.Create(CultureInfo.InvariantCulture, $"+{points} {(points == 1 ? "pt" : "pts")}!");

    private static int SquaredDistance(int index, int other, int columns)
    {
        int rows = (index / columns) - (other / columns);
        int cols = (index % columns) - (other % columns);
        return (rows * rows) + (cols * cols);
    }

    private async Task StartFirstRoundAsync()
    {
        GameSetup setup = _session.CurrentSetup;
        try
        {
            if (setup.Style == PlayStyle.Daily)
            {
                await AwaitReadyAsync(setup).ConfigureAwait(true);
                return;
            }

            // Synchronous on purpose: the board is on screen the moment the game screen is.
            StartNewRound(setup);
            return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a {Setup} round", setup);
        }

        // Back to the Play hub, where the round was chosen, saying why.
        _errors?.Show(ErrorMessages.RoundStartFailed);
        await LeaveAsync<PlayViewModel>().ConfigureAwait(true);
    }

    // A Daily already played today goes back to the Play hub at once, saying so; any other waits on Ready?, its board
    // unseen and its try unspent.
    private async Task AwaitReadyAsync(GameSetup setup)
    {
        DailyDay day = await _daily.GetDayAsync(setup.DailyDate ?? _daily.Today).ConfigureAwait(true);
        if (day.ResultFor(setup.Board) is not null)
        {
            _errors?.Show(ErrorMessages.DailyAlreadyPlayed(setup.Board));
            await LeaveAsync<PlayViewModel>().ConfigureAwait(true);
            return;
        }

        StyleName = "Daily";
        IsDaily = true;
        ReadyText = $"Today's {GetModeDisplayName(setup.Board)} Daily: one try, under Tournament rules. The clock starts when you press Start.";
        IsAwaitingReady = true;
    }

    private async Task StartReadyDailyAsync()
    {
        if (!IsAwaitingReady)
        {
            return;
        }

        IsAwaitingReady = false;
        GameSetup setup = _session.CurrentSetup;
        try
        {
            await StartDailyAsync(setup).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a {Setup} round", setup);
            _errors?.Show(ErrorMessages.RoundStartFailed);
            await LeaveAsync<PlayViewModel>().ConfigureAwait(true);
        }
    }

    private async Task LeaveReadyAsync()
    {
        if (!IsAwaitingReady)
        {
            return;
        }

        IsAwaitingReady = false;
        await LeaveAsync<PlayViewModel>().ConfigureAwait(true);
    }

    private async Task StartDailyAsync(GameSetup setup)
    {
        // One ranked attempt per board per day, spent before the board shows: quitting and coming back, or restarting
        // the game, never brings the same Daily back.
        if (!await _daily.TryBeginAsync(setup).ConfigureAwait(true))
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("The {Board} Daily of {Date} was already played; back to the Play hub", setup.Board, setup.DailyDate);
            }

            _errors?.Show(ErrorMessages.DailyAlreadyPlayed(setup.Board));

            await LeaveAsync<PlayViewModel>().ConfigureAwait(true);
            return;
        }

        if (_disposed)
        {
            // The screen closed while the attempt was being spent: it stays spent, with nothing found.
            return;
        }

        StartNewRound(setup);

        // The window was left while the try was being spent: the round starts paused, before its clock has run.
        if (_pauseAsItStarts)
        {
            _pauseAsItStarts = false;
            Pause(playSound: false);
        }

        // The board was solved as the round started, so the record learns its word count at once.
        _daily.SaveProgress(_currentRound!);
    }

    private async Task LeaveAsync<TViewModel>()
        where TViewModel : ViewModelBase
    {
        // This can run while the navigation that created this screen is still in progress, so leave it only once that
        // navigation has finished; navigating away from inside it would be overwritten.
        await Task.Yield();
        if (!_disposed)
        {
            _navigation.NavigateTo<TViewModel>();
        }
    }

    private void StartNewRound(GameSetup setup)
    {
        GameRound round = _gameEngine.StartRound(setup);
        _onlineRound = _online?.Take(setup);
        if (_onlineRound is { } competition)
        {
            var faces = Enumerable.Range(0, round.Board.Rows * round.Board.Columns).Select(index => round.Board[index / round.Board.Columns, index % round.Board.Columns].Letter);
            if (!faces.SequenceEqual(competition.Ticket.Board, StringComparer.Ordinal))
            {
                throw new InvalidDataException("The installed game did not reproduce the online board.");
            }
        }

        OnPropertyChanged(nameof(IsOnlineRound));
        _currentRound = round;
        IsTimed = round.IsTimed;
        TimerDuration = round.TimerDuration ?? TimeSpan.Zero;
        TimeRemaining = round.TimerDuration ?? TimeSpan.Zero;
        _lastAnnouncedSecond = int.MaxValue;
        ModeName = GetModeDisplayName(round.Mode);
        StyleName = _onlineRound?.Ticket.DisplayName ?? GetSetupDisplayName(round.Setup);
        LastSubmissionFeedback = "Drag through touching letters to make a word.";
        IsDaily = round.Setup.Style == PlayStyle.Daily;
        Score = 0;
        FoundWords.Clear();

        GameBoard board = round.Board;
        BoardRows = board.Rows;
        BoardColumns = board.Columns;

        // Calculate tile sizing based on board dimensions
        UpdateBoardSizing(board.Rows);

        // Numbers and Cipher change only what the tiles show. A Cipher round's key and start reveals come from the board
        // seed, so a board code brings the same puzzle back.
        DisplayVariant = round.Setup.DisplayVariant;
        _cipher = IsCipher ? CipherBoard.Start(board, CipherBoard.SeedFor(round)) : null;
        TileDisplay display = new(
            DisplayVariant,
            _cipher,
            TileFontSize,
            TileFontSize * SymbolScale,
            TileFontSize * PairSymbolScale,
            TileSize * MarkScale,
            TileSize * PairMarkScale);

        Tiles.Clear();
        for (int row = 0; row < board.Rows; row++)
        {
            for (int col = 0; col < board.Columns; col++)
            {
                BoardCell cell = board[row, col];
                Tiles.Add(new TileViewModel(cell.Letter, row, col, cell.IsBlocked, display));
            }
        }

        CipherKey = _cipher is { } cipher ? new CipherKeyViewModel(cipher) : null;
        UpdateCurrentWordFromPath();

        // Hints and the words-left panel need the board's words, which the engine solves when such a round starts.
        bool solved = round.AllPossibleWords is not null;
        HintsEnabled = round.Setup.HintsEnabled && solved;
        _hints = HintsEnabled ? _hintService.Start(round) : null;
        HintsUsed = round.HintsUsed;
        WordsLeft = round.Setup.Style == PlayStyle.Casual && solved ? new WordsLeftViewModel(round) : null;

        StartMatchFeed();
        _audioManager.SoundEffects.Play(SoundEffect.RoundStart);
        _timer.Start();
        RaiseCommandStatesChanged();
    }

    private void UpdateBoardSizing(int gridSize)
    {
        switch (gridSize)
        {
            case 5:
                TileSize = 56;
                TileMarginThickness = new Thickness(3);
                TileFontSize = 20;
                BoardStageSize = 332;
                break;
            case 6:
                TileSize = 46;
                TileMarginThickness = new Thickness(3);
                TileFontSize = 16;
                BoardStageSize = 336;
                break;
            default:
                TileSize = 72;
                TileMarginThickness = new Thickness(4);
                TileFontSize = 24;
                BoardStageSize = 328;
                break;
        }
    }

    private void AddTileToPath(TileViewModel tile)
    {
        _selectedPath.Add(tile);
        tile.IsSelected = true;
        tile.SelectionOrder = _selectedPath.Count;
        _audioManager.SoundEffects.Play(Audio.SoundEffect.TileClick);
        UpdateCurrentWordFromPath();
        _effects.TileSelected(TileIndexOf(tile));
        _effects.PathUpdated(PathTileIndices());
    }

    private int TileIndexOf(TileViewModel tile) => (tile.Row * BoardColumns) + tile.Column;

    private int TileIndexOf(BoardCell cell) => (cell.Row * BoardColumns) + cell.Column;

    private TileViewModel? TileAt(BoardCell cell)
    {
        int index = TileIndexOf(cell);
        return index >= 0 && index < Tiles.Count ? Tiles[index] : null;
    }

    private int[] PathTileIndices()
    {
        int[] indices = new int[_selectedPath.Count];
        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] = TileIndexOf(_selectedPath[i]);
        }

        return indices;
    }

    private void UpdateCurrentWordFromPath()
    {
        CurrentWord = string.Concat(_selectedPath.Select(t => t.Letter));
        CurrentWordText = DisplayVariant switch
        {
            GameVariants.Numbers => NumbersVariant.TraceText(_selectedPath.Select(t => t.Letter)),
            GameVariants.Cipher => string.Empty,
            _ => CurrentWord,
        };

        CurrentWordTokens.Clear();
        if (IsCipher)
        {
            foreach (WordTokenViewModel token in WordTokenViewModel.From(_selectedPath.SelectMany(t => t.CipherCells)))
            {
                CurrentWordTokens.Add(token);
            }
        }
    }

    private void ClearSelection()
    {
        bool hadPath = _selectedPath.Count > 0;
        foreach (TileViewModel tile in _selectedPath)
        {
            tile.IsSelected = false;
            tile.SelectionOrder = 0;
        }

        _selectedPath.Clear();
        UpdateCurrentWordFromPath();
        if (hadPath)
        {
            _effects.PathUpdated(Array.Empty<int>());
        }
    }

    private void SubmitDraggedWord(string word, int[] pathTiles)
    {
        if (_onlineRound?.Match?.Id is { } match && _online is not null)
        {
            if (_movesInFlight.Add(word))
            {
                _matchSubmissions = SubmitToMatchAsync(_matchSubmissions, match, word, pathTiles);
            }

            return;
        }

        AcceptDraggedWord(word, pathTiles);
    }

    private void AcceptDraggedWord(string word, int[] pathTiles)
    {
        WordResult result = _gameEngine.SubmitWord(word);
        ProcessWordResult(result);
        RaiseWordEffects(result, pathTiles);
        if (result.Status == WordStatus.Valid)
        {
            // Only a valid word reveals Cipher letters: an invalid trace, a word found again or a hint never does.
            RevealLetters(result, pathTiles[^1]);
            CountFoundWord(result.Word);
            _onlineRound?.Record(pathTiles);
            if (IsDaily && _currentRound is { } round)
            {
                // Saved as it is played, so a Daily cut short (even by a crash) keeps its score.
                _daily.SaveProgress(round);
            }
        }
    }

    private void RevealLetters(WordResult result, int lastTile)
    {
        if (_cipher is not { } cipher)
        {
            return;
        }

        IReadOnlyList<char> revealed = cipher.Reveal(result.Word);
        if (revealed.Count == 0)
        {
            return;
        }

        // The reveal runs out from where the word ended: the nearest tiles turn first.
        int columns = BoardColumns;
        int[] turned = [
            .. Tiles
                .Select((tile, index) => (Tile: tile, Index: index))
                .Where(entry => entry.Tile.Reveal(revealed))
                .Select(entry => entry.Index)
                .OrderBy(index => SquaredDistance(index, lastTile, columns))
                .ThenBy(index => index)
        ];
        _effects.TilesRevealed(turned);
        CipherKey?.Refresh(revealed);

        // The last reveal solves the Cipher: its unlock flourish takes the reveal tink's place.
        _audioManager.SoundEffects.Play(cipher.IsComplete ? SoundEffect.CipherSolved : SoundEffect.CipherReveal);
        string points = PointsText(result.Points);
        LastSubmissionFeedback = cipher.IsComplete
            ? points + " Cipher solved: every letter is revealed."
            : points + " Revealed " + string.Join(", ", revealed);
    }

    private void RaiseWordEffects(WordResult result, int[] pathTiles)
    {
        switch (result.Status)
        {
            case WordStatus.Valid:
                _effects.WordAccepted(pathTiles, result.WordLength, result.Points);
                _effects.ScorePopped(pathTiles[^1], string.Create(CultureInfo.InvariantCulture, $"+{result.Points}"));
                break;
            case WordStatus.TooShort:
                // A slip of two tiles only gets the text feedback: no shake.
                break;
            default:
                _effects.WordRejected(pathTiles);
                break;
        }
    }

    private void CountFoundWord(string word)
    {
        OnPropertyChanged(nameof(FoundCountText));
        if (_hints?.OnWordFound(word) == true)
        {
            ShowHint(null);
        }

        switch (WordsLeft?.CountFound(word) ?? WordsLeftChange.None)
        {
            case WordsLeftChange.GroupCompleted:
                _audioManager.SoundEffects.Play(SoundEffect.LengthComplete);
                break;
            case WordsLeftChange.BoardCleared:
                CelebrateClearedBoard();
                break;
            default:
                break;
        }

        OnPropertyChanged(nameof(FoundCountText));
        RaiseCommandStatesChanged();
    }

    private void CelebrateClearedBoard()
    {
        // Every word found: the whole board bursts and hops to the fanfare, then the round ends by itself once the
        // fanfare has played out.
        LastSubmissionFeedback = "Board cleared! Every word found.";
        _audioManager.SoundEffects.Play(SoundEffect.BoardCleared);
        int[] everyTile = [.. Tiles.Where(tile => !tile.IsBlocked).Select(TileIndexOf)];
        _effects.WordAccepted(everyTile, CelebrationWordLength, 0);
        _boardClearedTicks = BoardClearedFinishTicks;
    }

    private bool CanHint() => HintsEnabled && CanAct() && _hints?.CanHint == true;

    private void OnHint()
    {
        if (!CanHint() || _hints is not { } hints)
        {
            return;
        }

        if (IsDragging)
        {
            IsDragging = false;
            ClearSelection();
        }

        Hint? hint = hints.Request();
        HintsUsed = hints.HintsUsed;
        if (hint is null)
        {
            ShowHint(null);
            return;
        }

        ShowHint(hint);
        int start = TileIndexOf(hint.StartTile);
        _effects.HintPulse(start);
        if (hint.Tier >= HintTier.Opening)
        {
            _effects.HintTrail([.. hint.RevealedPath.Select(TileIndexOf)]);
        }

        (SoundEffect chime, SoundPlayOptions pitch) = HintSound(hint.Tier);
        _audioManager.SoundEffects.Play(chime, pitch);
        RaiseCommandStatesChanged();
    }

    private void ShowHint(Hint? hint)
    {
        foreach (TileViewModel tile in Tiles)
        {
            tile.IsHintStart = false;
            tile.IsHintNext = false;
        }

        OnPropertyChanged(nameof(CurrentHint));
        if (hint is null)
        {
            HintText = string.Empty;
            return;
        }

        TileAt(hint.StartTile)?.IsHintStart = true;
        if (hint.Tier >= HintTier.Opening && hint.Path.Count >= Hint.OpeningTiles)
        {
            TileAt(hint.Path[1])?.IsHintNext = true;
        }

        HintText = hint.Tier switch
        {
            HintTier.StartTile => "A word starts on the glowing tile",
            HintTier.Opening => string.Create(CultureInfo.InvariantCulture, $"{hint.Length} letters, starting with the glowing pair"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{hint.Length} letters: trace the ghost trail"),
        };
    }

    private void OnRotate()
    {
        if (!CanAct() || _currentRound is not { } round)
        {
            return;
        }

        if (IsDragging)
        {
            IsDragging = false;
            ClearSelection();
        }

        round.RecordRotation();
        QuarterTurns = BoardRotation.Normalize(round.Rotations);
        foreach (TileViewModel tile in Tiles)
        {
            tile.ShowRotated(BoardRows, BoardColumns, QuarterTurns);
        }

        RotationCount = round.Rotations;
        _audioManager.SoundEffects.Play(SoundEffect.BoardTurn);
    }

    private bool CanAct() => !IsPaused && !IsConfirmingFinish && _currentRound?.State == GameRoundState.Playing;

    private bool CanFinish() => IsUntimed && CanAct();

    private void OnFinish()
    {
        if (!CanFinish())
        {
            return;
        }

        if (IsDragging)
        {
            IsDragging = false;
            ClearSelection();
        }

        // The round is held while the player decides, so play time stops counting.
        _gameEngine.PauseRound();
        if (_onlineRound is null)
        {
            _timer.Stop();
        }

        _audioManager.SoundEffects.Play(SoundEffect.Pause);
        IsConfirmingFinish = true;
    }

    private void OnCancelFinish()
    {
        if (!IsConfirmingFinish)
        {
            return;
        }

        _gameEngine.ResumeRound();
        _audioManager.SoundEffects.Play(SoundEffect.Resume);
        IsConfirmingFinish = false;
        _timer.Start();
    }

    private async Task ConfirmFinishAsync()
    {
        if (!IsConfirmingFinish)
        {
            return;
        }

        IsConfirmingFinish = false;

        // Finishing has its own sting, in place of the round-end sound a timer plays.
        await EndRoundAsync(SoundEffect.FinishSting).ConfigureAwait(true);
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        try
        {
            await OnClockTickAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error during timer tick");
        }
    }

    private void AnnounceCountdown(TimeSpan remaining)
    {
        // The HUD shows truncated whole seconds, so a new second begins when the floor drops.
        int wholeSecond = (int)remaining.TotalSeconds;
        if (wholeSecond >= _lastAnnouncedSecond)
        {
            return;
        }

        _lastAnnouncedSecond = wholeSecond;
        if (wholeSecond < 1)
        {
            return;
        }

        if (wholeSecond <= TimerWarningThresholdSeconds)
        {
            _audioManager.SoundEffects.Play(SoundEffect.TimerWarning);
        }
        else if (wholeSecond <= TimerTickThresholdSeconds)
        {
            _audioManager.SoundEffects.Play(SoundEffect.TimerTick);
        }
    }

    private void ProcessWordResult(WordResult result)
    {
        if (result.Status == WordStatus.Valid)
        {
            FoundWords.Add(result);
            SortFoundWords();
        }

        Score = _currentRound?.Score ?? 0;

        _audioManager.SoundEffects.Play(result.Status == WordStatus.Valid ? ValidWordSound(result.WordLength) : SoundEffect.WordInvalid);

        LastSubmissionFeedback = result.Status switch
        {
            WordStatus.Valid => PointsText(result.Points),
            WordStatus.AlreadyFound => "Already found!",
            WordStatus.NotInDictionary => "Not a word!",
            WordStatus.NotOnBoard => "Not on board!",
            WordStatus.TooShort => "Too short!",
            _ => string.Empty,
        };
    }

    private bool CanPause() => !IsPaused && !IsConfirmingFinish && _currentRound?.State == GameRoundState.Playing;

    private void OnPause() => Pause(playSound: true);

    private void Pause(bool playSound)
    {
        if (!CanPause())
        {
            return;
        }

        // A trace in hand is canceled, never judged: a pointer-up lost while the window was away must not submit it.
        if (IsDragging)
        {
            IsDragging = false;
            ClearSelection();
        }

        _gameEngine.PauseRound();
        if (_onlineRound is null)
        {
            _timer.Stop();
        }

        _effects.ClearEffects();
        if (playSound)
        {
            _audioManager.SoundEffects.Play(SoundEffect.Pause);
        }

        IsPaused = true;
    }

    private void OnResume()
    {
        _gameEngine.ResumeRound();
        RestoreMatchWords();
        _audioManager.SoundEffects.Play(SoundEffect.Resume);
        _timer.Start();
        IsPaused = false;
    }

    /// <summary>
    /// Ends the round, records it and shows the results.
    /// </summary>
    /// <param name="endSound">
    /// The one sound that marks the end: <see cref="SoundEffect.RoundEnd"/> when the timer runs out,
    /// <see cref="SoundEffect.FinishSting"/> when the player finishes, or <see langword="null"/> after a cleared board,
    /// whose fanfare already played.
    /// </param>
    private Task EndRoundAsync(SoundEffect? endSound)
    {
        if (_roundWrite.IsCompleted)
        {
            _roundWrite = FinishAndSaveRoundAsync(endSound);
        }

        return _roundWrite;
    }

    private async Task FinishAndSaveRoundAsync(SoundEffect? endSound)
    {
        _timer.Stop();
        IsTimerWarning = false;
        _boardClearedTicks = 0;

        if (_currentRound is not { State: not GameRoundState.Ended } ending)
        {
            return;
        }

        // The last words may still be on their way to the match. The service has the final say, so a slow one holds the
        // results back only briefly.
        await Task.WhenAny(_matchSubmissions, Task.Delay(_lastWordsLimit, CancellationToken.None)).ConfigureAwait(true);
        if (_disposed || !ReferenceEquals(_currentRound, ending))
        {
            return;
        }

        _currentRound = null;
        RaiseCommandStatesChanged();
        _effects.ClearEffects();

        try
        {
            if (endSound is { } sound)
            {
                _audioManager.SoundEffects.Play(sound);
            }

            GameRound completedRound = _gameEngine.EndRound();
            if (_playerJournal is not null)
            {
                var activity = new Core.Arcade.PlayerActivity(
                    $"words-{completedRound.JournalId:N}",
                    DateOnly.FromDateTime(completedRound.StartedAtLocal.DateTime),
                    completedRound.ValidWordCount,
                    completedRound.Score,
                    completedRound.SubmittedWords.Count(w => w.Status == WordStatus.Valid && w.WordLength >= 5),
                    Cleared: completedRound.CompletionPercentage >= 100);
                try
                {
                    await _playerJournal.RecordAsync(activity).ConfigureAwait(true);
                }
                catch (Microsoft.Data.Sqlite.SqliteException error)
                {
                    _logger.LogError(error, "Could not update the player journal after a Words round");
                }
            }

            bool ranked = completedRound.Setup.IsRanked;
            bool daily = completedRound.Setup.Style == PlayStyle.Daily;

            // A Daily that ran to the end of its timer is recorded first: its result and the streak move together.
            DailyCompletion? dailyCompletion = daily ? await _daily.CompleteAsync(completedRound).ConfigureAwait(true) : null;

            // Retrieve current stats before persistence so "personal best" checks
            // compare against the pre-round values while cumulative totals reflect
            // this round (avoiding an off-by-one on achievements like "First Words").
            GameStatistics stats = await _statisticsService.GetStatisticsAsync().ConfigureAwait(true);
            stats.TotalRoundsPlayed++;
            stats.TotalWordsFound += completedRound.ValidWordCount;
            if (ranked)
            {
                stats.RankedRoundsPlayed++;
            }

            List<Achievement> unlocked = [.. _achievementService.CheckAchievements(completedRound, stats)];
            if (dailyCompletion is { Recorded: true } completion)
            {
                unlocked.AddRange(_achievementService.RecordBest(DailyStreak.BestStreakCounter, completion.Streak.Best));
            }

            // Casual, Custom and Practice are unranked, and a Daily is ranked in the Daily records: none of them ever
            // reaches a high-score table.
            HighScoreEntry? highScoreEntry = ranked && !daily && _onlineRound is null
                ? await _highScoreService.TryRecordScoreAsync(completedRound).ConfigureAwait(true)
                : null;

            // First place in its table is a big moment: the results open the trophy stage.
            bool firstInTable = highScoreEntry is not null && await IsFirstInTableAsync(completedRound, highScoreEntry).ConfigureAwait(true);
            await _statisticsService.UpdateStatisticsAsync(completedRound).ConfigureAwait(true);

            foreach (Achievement achievement in unlocked)
            {
                await _achievementRepository.SaveAsync(achievement).ConfigureAwait(true);
            }

            if (unlocked.Count > 0)
            {
                _audioManager.SoundEffects.Play(SoundEffect.AchievementUnlock);
                foreach (Achievement achievement in unlocked)
                {
                    _toastService.Show(achievement);
                }
            }

            _navigation.NavigateTo<RoundResultsViewModel>();
            if (_navigation.CurrentViewModel is RoundResultsViewModel resultsVm)
            {
                resultsVm.LoadResults(completedRound, isNewHighScore: highScoreEntry is not null, dailyCompletion, firstInTable, _onlineRound?.Ticket);
                if (_online is not null && _onlineRound is { } onlineGame)
                {
                    // The round is saved: its online receipt arrives on the results screen in its own time.
                    _ = resultsVm.ShowOnlineReceiptAsync(_online.FinishAsync(onlineGame));
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error ending round");
            _navigation.NavigateTo<MainMenuViewModel>();
        }
    }

    private void OnQuit()
    {
        if (_onlineRound?.Match?.Id is { } matchId && _online is not null)
        {
            _ = ConcedeAsync(matchId);
        }

        _timer.Stop();
        IsTimerWarning = false;
        _effects.ClearEffects();

        try
        {
            if (_currentRound != null && _currentRound.State != GameRoundState.Ended)
            {
                GameRound quit = _gameEngine.EndRound();
                _currentRound = null;
                if (quit.Setup.Style == PlayStyle.Daily)
                {
                    // Quitting spends the Daily: the score so far is kept, but the streak doesn't move.
                    RecordDailyQuit(quit);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error ending round during quit");
            _currentRound = null;
        }

        RaiseCommandStatesChanged();

        _navigation.NavigateTo<MainMenuViewModel>();
    }

    private void OnSettings()
    {
        _navigation.NavigateToPreservingCurrent<SettingsViewModel>();
    }

    // Whether a recorded score now leads its high-score table. A table that can't be read leaves the round on the award
    // card, logged.
    private async Task<bool> IsFirstInTableAsync(GameRound round, HighScoreEntry entry)
    {
        try
        {
            IReadOnlyList<HighScoreEntry>? top = await _highScoreService.GetTopScoresAsync(HighScoreTable.For(round.Setup), 1).ConfigureAwait(true);
            return top is { Count: > 0 } && top[0].Id == entry.Id;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not read the high-score table after a record; the results show the award card");
            return false;
        }
    }

    private void RecordDailyQuit(GameRound round) => _ = RecordDailyQuitAsync(round);

    private async Task RecordDailyQuitAsync(GameRound round)
    {
        try
        {
            await _daily.QuitAsync(round).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not record the quit Daily; the score saved so far stands");
        }
    }

    private void SortFoundWords()
    {
        List<WordResult> sorted = FoundWords
            .OrderByDescending(word => word.WordLength)
            .ThenBy(word => word.Word, StringComparer.OrdinalIgnoreCase)
            .ToList();

        FoundWords.Clear();
        foreach (WordResult word in sorted)
        {
            FoundWords.Add(word);
        }
    }

    private void RefreshGroupedFoundWords()
    {
        List<FoundWordGroup> groups = FoundWords
            .GroupBy(word => word.WordLength)
            .OrderByDescending(group => group.Key)
            .Select(group => new FoundWordGroup(
                group.Key,
                group.OrderBy(word => word.Word, StringComparer.OrdinalIgnoreCase).ToList(),
                showsNumbers: IsNumbers))
            .ToList();

        GroupedFoundWords.Clear();
        foreach (FoundWordGroup group in groups)
        {
            GroupedFoundWords.Add(group);
        }
    }

    private void RaiseCommandStatesChanged()
    {
        ((RelayCommand)PauseCommand).RaiseCanExecuteChanged();
        ((RelayCommand)ResumeCommand).RaiseCanExecuteChanged();
        ((RelayCommand)SettingsCommand).RaiseCanExecuteChanged();
        ((RelayCommand)HintCommand).RaiseCanExecuteChanged();
        ((RelayCommand)RotateCommand).RaiseCanExecuteChanged();
        ((RelayCommand)FinishCommand).RaiseCanExecuteChanged();
        ((RelayCommand)ConfirmFinishCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CancelFinishCommand).RaiseCanExecuteChanged();
    }
}
