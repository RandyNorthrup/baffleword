// <copyright file="ArcadeGameViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Results;
using Baffleword.Core.Services;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging;

/// <summary>
/// The Arcade game screen: a world's Level Run or an Endless run on the living board. The board is traced with the
/// pointer or spatial keyboard trace; a valid word scores, steps the combo, may start Fever and cascades the board. The HUD
/// shows the score against the target and its stars, the clock (slowed or frozen), the combo's heat and multiplier,
/// Fever, the coins and the three consumable slots (keys 1 to 3). Between levels the run shows its result and the shop;
/// at the end it shows the run's result. Progress, coins and runs are saved as they end, and the achievement events go
/// to the achievement service.
/// </summary>
public sealed partial class ArcadeGameViewModel : ViewModelBase, IDisposable, IPausesWhenInactive, IEscapeHandler, IFlushesOnExit
{
    /// <summary>The fewest tiles a trace must cover to be judged; a single tile is never a word.</summary>
    public const int MinimumSubmittedTiles = 2;

    /// <summary>The clock's state while a Slow-mo waits out a freeze.</summary>
    public const string FrozenWithSlowWaiting = "Frozen · Slow-mo waiting";

    /// <summary>Why another Slow-mo is refused while one waits out a freeze.</summary>
    public const string SlowWaitingFeedback = "Slow-mo is waiting out the freeze";

    /// <summary>The feedback when the bank couldn't be saved; what it holds stays, and is saved with the next change.</summary>
    public const string BankNotSavedText = "Your bank couldn't be saved; it will be saved with your next change";

    /// <summary>The sheet the Continue's revive plays over the clock (G-5).</summary>
    public const string ReviveSheet = "revive_sequence";

    /// <summary>How often the clock ticks while a level is played.</summary>
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>How long a burst tile pops before it leaves the board.</summary>
    public static readonly TimeSpan BurstTime = TimeSpan.FromSeconds(ArcadeCascadePlanner.PopSeconds);

    /// <summary>How long a used wildcard shows its letter and pops before it leaves (its reveal's frames 7 and 8, then the pop).</summary>
    public static readonly TimeSpan RevealTime = TimeSpan.FromSeconds(ArcadeCascadePlanner.RevealSeconds);

    /// <summary>How long a burst tile fades under reduced motion.</summary>
    public static readonly TimeSpan ReducedMotionBurstTime = TimeSpan.FromSeconds(ArcadeCascadePlanner.FadeSeconds);

    /// <summary>The time left at which the clock turns to its warning color and counts down aloud.</summary>
    public static readonly TimeSpan LowTime = TimeSpan.FromSeconds(10);

    private const double StandardTileSize = 88;
    private const double BigTileSize = 72;
    private const double TileGapSize = 8;
    private const double BigTileGapSize = 6;

    private readonly ArcadeLaunchRequest _request;
    private readonly ILookService? _looks;
    private readonly Services.Online.OnlineService? _online;
    private readonly ArcadeRecording? _onlineInput;
    private readonly IClipboardService? _clipboard;
    private readonly IArcadeProgressService _progress;
    private readonly IArcadeEconomyService _economy;
    private readonly IAchievementService _achievements;
    private readonly IAchievementRepository _achievementRepository;
    private readonly IToastService _toasts;
    private readonly IDictionaryProvider _dictionary;
    private readonly IBoardSolver _solver;
    private readonly INavigationService _navigation;
    private readonly IAudioManager _audio;
    private readonly ArcadeSounds _arcadeSounds;
    private readonly IFxService _effects;
    private readonly IEffectsSettings _effectsSettings;
    private readonly TimeProvider _time;
    private readonly ILogger<ArcadeGameViewModel> _logger;
    private readonly DispatcherTimer _timer;
    private readonly List<ArcadeTileViewModel> _path = [];
    private readonly List<(ArcadeTileViewModel Tile, TimeSpan DueAt)> _bursting = [];
    private readonly Dictionary<int, ArcadeTileViewModel> _byId = [];
    private readonly IIntroCardStore? _introStore;
    private readonly SpriteLibrary? _sprites;
    private readonly SpritePackSlot _nextPacks;
    private readonly CancellationTokenSource _closing = new();
    private readonly Queue<IntroCard> _introQueue = new();
    private readonly HashSet<string> _spellElements = new(StringComparer.Ordinal);

    private ArcadeRun? _run;
    private ArcadeSession? _session;
    private string? _shareText;
    private ArcadeWorld? _world;
    private DateTime _runStartedUtc;
    private long _lastTick;
    private TimeSpan _playClock;
    private ArcadeTileViewModel? _inspected;
    private string _boardGoal = string.Empty;
    private string _goalProgress = string.Empty;
    private string? _feedbackIcon;
    private int _lastWarnedSecond = int.MaxValue;
    private bool _disposed;
    private bool _isEnding;
    private Task _endSave = Task.CompletedTask;
    private bool _isContinuing;
    private bool _pauseAfterContinue;
    private bool _leaving;
    private bool _readingCards;
    private int _rankedStagesStarted;
    private string _onlineResult = string.Empty;
    private HashSet<string>? _seenCards;
    private TilePosition? _lastDug;
    private IntroCardViewModel? _intro;
    private int _introCount;
    private int _introShown;
    private bool _introStartsTheClock;
    private SpritePackLease? _packs;
    private Task _chargeSaves = Task.CompletedTask;
    private int _runExplosions;
    private bool _isAnchorHolding;
    private ArcadeTick? _heldTick;
    private BossStageViewModel? _boss;
    private ArcadeLevelResult? _offeredFailure;
    private bool _isContinueOffered;
    private FxBoardLayout _boardLayout = FxBoardLayout.Empty;

    private ArcadePhase _phase = ArcadePhase.Loading;
    private bool _isPaused;
    private bool _isDragging;
    private int _rows = 4;
    private int _columns = 4;
    private ViewModelBase? _bossStage;
    private string _title = string.Empty;
    private string _levelText = string.Empty;
    private int _score;
    private IReadOnlyList<int> _starScores = [];
    private string _timeText = "0:00";
    private double _timeProgress = 1;
    private bool _isTimeLow;
    private bool _isSlowed;
    private bool _isFrozen;
    private bool _isSlowWaiting;
    private string _comboText = "×1.00";
    private double _comboFill;
    private ComboHeat _comboHeat;
    private bool _isFever;
    private string _feverText = string.Empty;
    private int _coins;
    private string _feedbackText = string.Empty;
    private bool _isFeedbackGood;
    private bool _isFeedbackBad;
    private string _currentWord = string.Empty;
    private string _resultTitle = string.Empty;
    private string _resultScoreText = string.Empty;
    private string _resultDetailText = string.Empty;
    private string _resultCoinsText = string.Empty;
    private string _resultBestText = string.Empty;
    private TrophyMoment? _trophy;
    private string _trophyScoreText = string.Empty;
    private int _resultStars;
    private string _shopMessage = string.Empty;
    private bool _reducedMotion;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeGameViewModel"/> class and starts the run the hub asked for.
    /// </summary>
    /// <param name="launch">The run the hub asked for.</param>
    /// <param name="progress">The Arcade's progress (it also holds the catalog).</param>
    /// <param name="economy">The coins, the bank and the loadout.</param>
    /// <param name="achievements">The achievement service the Arcade's events go to.</param>
    /// <param name="achievementRepository">Where unlocked achievements are saved.</param>
    /// <param name="toasts">Where unlocked achievements are announced.</param>
    /// <param name="dictionary">The word list.</param>
    /// <param name="solver">The board solver (board health and Hint).</param>
    /// <param name="navigation">Navigation.</param>
    /// <param name="audio">Sound.</param>
    /// <param name="effects">The effects service.</param>
    /// <param name="effectsSettings">The player's motion setting.</param>
    /// <param name="timeProvider">The clock play time is measured on.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="introCards">
    /// Where the intro cards seen are remembered; without it no intro card shows (previews and tests that don't need them).
    /// </param>
    /// <param name="sprites">The shared sprite library, whose packs a level takes as it starts; none without it.</param>
    /// <param name="looks">Updates scenery between challenge stages.</param>
    /// <param name="clipboard">Shares weekly and boss challenge results.</param>
    /// <param name="relics">The local collection for roaming visitor rewards.</param>
    /// <param name="playerJournal">Lifetime experience and daily quest progress.</param>
    /// <param name="online">Opt-in ranked Arcade verifier.</param>
    public ArcadeGameViewModel(
        ArcadeLaunch launch,
        IArcadeProgressService progress,
        IArcadeEconomyService economy,
        IAchievementService achievements,
        IAchievementRepository achievementRepository,
        IToastService toasts,
        IDictionaryProvider dictionary,
        IBoardSolver solver,
        INavigationService navigation,
        IAudioManager audio,
        IFxService effects,
        IEffectsSettings effectsSettings,
        TimeProvider timeProvider,
        ILogger<ArcadeGameViewModel> logger,
        IIntroCardStore? introCards = null,
        SpriteLibrary? sprites = null,
        ILookService? looks = null,
        IClipboardService? clipboard = null,
        IArcadeRelicStore? relics = null,
        IPlayerJournalStore? playerJournal = null,
        Services.Online.OnlineService? online = null)
    {
        ArgumentNullException.ThrowIfNull(launch);
        _relics = relics;
        _playerJournal = playerJournal;
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        _achievements = achievements ?? throw new ArgumentNullException(nameof(achievements));
        _achievementRepository = achievementRepository ?? throw new ArgumentNullException(nameof(achievementRepository));
        _toasts = toasts ?? throw new ArgumentNullException(nameof(toasts));
        _dictionary = dictionary ?? throw new ArgumentNullException(nameof(dictionary));
        _solver = solver ?? throw new ArgumentNullException(nameof(solver));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _arcadeSounds = new ArcadeSounds(_audio.SoundEffects);
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _effectsSettings = effectsSettings ?? throw new ArgumentNullException(nameof(effectsSettings));
        _time = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _introStore = introCards;
        _sprites = sprites;
        _nextPacks = new SpritePackSlot(sprites);
        _visitorPacks = new SpritePackSlot(sprites);
        _companionPacks = new SpritePackSlot(sprites);
        _looks = looks;
        _clipboard = clipboard;

        // The run and its look are known now, before the screen shows: the look director asks for the look as the
        // screen is navigated to, while the run itself starts after an asynchronous load.
        _request = launch.Current;
        _online = online;
        _onlineInput = _request.OnlineTicket is null ? null : new ArcadeRecording();
        Mode = _request.Mode;
        Look = _request.LookIn(progress.Catalog);
        Weather = new ArcadeWeatherViewModel(effects, progress.Catalog.Tuning.Weather);
        Targeting = new ArcadeTargetingViewModel();
        Targeting.Confirmed += OnTargetsPicked;
        Targeting.Canceled += OnTargetingCanceled;

        PauseCommand = new RelayCommand(OnPause, () => IsPlaying && !IsPaused && !_isEnding && Intro is null);
        EscapeCommand = new RelayCommand(OnEscape);
        ResumeCommand = new RelayCommand(OnResume, () => IsPaused);
        QuitCommand = new RelayCommand(() => _ = QuitAsync());
        SpellbookCommand = new RelayCommand(() =>
        {
            Pause(playSound: false);
            _navigation.NavigateToPreservingCurrent<TileopediaViewModel>();
            if (_navigation.CurrentViewModel is TileopediaViewModel book)
            {
                book.OpenSpellbook(_world?.Id ?? "endless", _world?.Name ?? "Endless");
            }
        });
        JournalCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<TileopediaViewModel>());
        SettingsCommand = new RelayCommand(OpenSettings, () => IsPaused);
        ShareChallengeCommand = new RelayCommand(() => _ = ShareChallengeAsync());
        ShopLoadoutCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<LoadoutViewModel>(), () => IsShopOpen);
        ContinueCommand = new RelayCommand(ContinueAfterLevel, () => Phase == ArcadePhase.LevelComplete);
        FinishStageCommand = new RelayCommand(() => _ = FinishScoredStageAsync(), () => CanFinishStage);
        NextLevelCommand = new RelayCommand(() => _ = StartSafelyAsync(StartLevelAsync), () => Phase == ArcadePhase.Shop);
        RetryCommand = new RelayCommand(() => _ = StartSafelyAsync(RetryAsync), () => CanLeaveResult && Phase is ArcadePhase.LevelFailed or ArcadePhase.WorldCleared or ArcadePhase.EndlessOver);
        UseExtraLifeCommand = new RelayCommand(() => _ = UseExtraLifeAsync(), () => CanLeaveResult && IsContinueOffered);
        BackToArcadeCommand = new RelayCommand(() => _ = QuitAsync(), () => CanLeaveResult);

        int slots = Math.Max(1, economy.Economy.LoadoutSlots);
        for (int i = 0; i < slots; i++)
        {
            Slots.Add(new ArcadeSlotViewModel(i, slot => _ = UseSlotAsync(slot)));
        }

        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += OnTimerTick;
        Initialization = StartSafelyAsync(StartAsync);
    }

    /// <summary>Raised when the board changes in a way the screen animates: a cascade or a Shake.</summary>
    public event EventHandler<ArcadeCascadeEventArgs>? CascadePlayed;

    /// <summary>Raised when tiles move without a word (a board turn, a Swap) or spinners turn, for the screen to animate.</summary>
    public event EventHandler<ArcadeTileMovesEventArgs>? TileMovesPlayed;

    /// <summary>Gets the task that sets the run up; the screen is ready once it completes.</summary>
    public Task Initialization { get; }

    /// <summary>Gets or sets where things are in the arcade overlay layer, for the effects played there.</summary>
    public IArcadeOverlayGeometry? Geometry { get; set; }

    /// <summary>Gets the run being played: a Level Run or Endless.</summary>
    public ArcadeMode Mode { get; private set; } = ArcadeMode.LevelRun;

    /// <summary>Gets a value indicating whether this is an Endless run.</summary>
    public bool IsEndless => Mode == ArcadeMode.Endless;

    /// <summary>
    /// Gets the look this screen asks for, known as soon as the screen exists: a Level Run's world, or for Endless the
    /// furthest world the player has reached (the menu look only for a world the catalog doesn't have).
    /// </summary>
    public LookContext Look { get; private set; }

    /// <summary>Gets a value indicating whether this board accepts bank items.</summary>
    public bool HasLoadout => Mode != ArcadeMode.WeeklyGauntlet && _onlineInput is null;

    /// <summary>Gets the result action leading to the appropriate competition.</summary>
    public string ReplayLabel => _request.OnlineTicket is null ? "Play Again" : "Online Play";

    /// <summary>Gets a value indicating whether the right rail shows the weekly course.</summary>
    public bool ShowsWeeklyTargets => Mode == ArcadeMode.WeeklyGauntlet;

    /// <summary>Gets the online verification result.</summary>
    public string OnlineResult { get => _onlineResult; private set => SetProperty(ref _onlineResult, value); }

    /// <summary>Gets the three score targets on this week's board, marked as the player advances.</summary>
    public string WeeklyTargets => _request.Challenge is { Mode: ArcadeMode.WeeklyGauntlet } course && _run is not null
        ? string.Join(Environment.NewLine, course.World.Levels.Select(level => $"{(level.Number < _run.LevelNumber ? "✓ " : string.Empty)}Stage {level.Number} · {level.Target:N0}"))
        : string.Empty;

    /// <summary>Gets the next action at a cleared stage.</summary>
    public string ContinueLabel => _request.Challenge is null ? "Continue to Shop" : "Next Stage";

    /// <summary>Gets the consequence of leaving the current game.</summary>
    public string QuitNote => Mode switch
    {
        ArcadeMode.Endless => "Quitting ends this run. Let the clock run out to bank its coins.",
        ArcadeMode.WeeklyGauntlet or ArcadeMode.BossRush => "Quitting ends this course. You can start it again from Arcade.",
        _ => "Finish this stage to bank its coins. Quitting ends the run and keeps your earlier stars.",
    };

    /// <summary>Gets the current optional objective's heading.</summary>
    public string BoardGoal { get => _boardGoal; private set => SetProperty(ref _boardGoal, value); }

    /// <summary>Gets the equipment active on the stage.</summary>
    public string Protection { get => _protection; private set => SetProperty(ref _protection, value); }

    /// <summary>Gets the hidden word's clue or the number of spaces lit.</summary>
    public string GoalProgress { get => _goalProgress; private set => SetProperty(ref _goalProgress, value); }

    /// <summary>Gets an active board-wide hazard or a ready magnet.</summary>
    public string BoardNotice => _session switch
    {
        { BoulderRow: { } row } => $"Boulder · trace outside row {row + 1}",
        { Board.IcicleColumn: { } column } => $"Fallen ice · column {column + 1}",
        { RainbowReady: true } => "Rainbow · next word ×3",
        { MagnetArmed: true } => "Magnet ready",
        _ when _inspected is { IsTelevision: true } tv => "Retro TV · " + tv.TelevisionReadout,
        _ => string.Empty,
    };

    /// <summary>Gets a value indicating whether the completed challenge can be shared.</summary>
    public bool CanShareChallenge => _shareText is not null;

    /// <summary>Gets the command to share a challenge result.</summary>
    public RelayCommand ShareChallengeCommand { get; }

    /// <summary>Gets the run's seed.</summary>
    public BoardSeed Seed => _run?.Seed ?? _session?.Seed ?? default;

    /// <summary>Gets the session being played, if any (for tests and the screen).</summary>
    public ArcadeSession? Session => _session;

    /// <summary>Gets the weather on the screen: its banner, its sky, its band and its particles.</summary>
    public ArcadeWeatherViewModel Weather { get; }

    /// <summary>Gets the picking of a targeted consumable's tiles (Wild, Swap, Hammer, Lightning Rod).</summary>
    public ArcadeTargetingViewModel Targeting { get; }

    /// <summary>
    /// Gets a value indicating whether the Anchor holds the board: its chain border shows from the moment it is used until
    /// it lets go (the board view drops the border into place as it starts, unless reduced motion holds it at once).
    /// </summary>
    public bool IsAnchorHolding
    {
        get => _isAnchorHolding;
        private set => SetProperty(ref _isAnchorHolding, value);
    }

    /// <summary>Gets the tiles on the board, burst ones included while they pop.</summary>
    public ObservableCollection<ArcadeTileViewModel> Tiles { get; } = [];

    /// <summary>Gets the consumable slots.</summary>
    public ObservableCollection<ArcadeSlotViewModel> Slots { get; } = [];

    /// <summary>Gets a value indicating whether at least one tool is equipped for the stage.</summary>
    public bool HasEquippedSlots => Slots.Any(slot => !slot.IsEmpty);

    /// <summary>Gets the shop's offers between levels.</summary>
    public ObservableCollection<ArcadeShopOfferViewModel> ShopOffers { get; } = [];

    /// <summary>Gets the board's rows.</summary>
    public int Rows
    {
        get => _rows;
        private set => SetProperty(ref _rows, value);
    }

    /// <summary>Gets the board's columns.</summary>
    public int Columns
    {
        get => _columns;
        private set => SetProperty(ref _columns, value);
    }

    /// <summary>
    /// Gets the boss stage shown above the board while the level has a boss, or <see langword="null"/>, when the stage's
    /// region stays collapsed (boss levels set it).
    /// </summary>
    public ViewModelBase? BossStage
    {
        get
        {
            return _bossStage;
        }

        internal set
        {
            if (SetProperty(ref _bossStage, value))
            {
                OnPropertyChanged(nameof(HasBossStage));
                OnPropertyChanged(nameof(BossStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether the level has a boss on the stage above the board.</summary>
    public bool HasBossStage => _bossStage is not null;

    /// <summary>Gets the boss health and attack status displayed on the side of the board.</summary>
    public BossStageViewModel? BossStatus => BossStage as BossStageViewModel;

    /// <summary>
    /// Gets a value indicating whether the failed level's card offers the Continue: a Level Run's level failed,
    /// the run's one Continue unused and an Extra Life in the bank.
    /// </summary>
    public bool IsContinueOffered
    {
        get
        {
            return _isContinueOffered;
        }

        private set
        {
            if (SetProperty(ref _isContinueOffered, value))
            {
                UseExtraLifeCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets the command that spends an Extra Life on the Continue.</summary>
    public RelayCommand UseExtraLifeCommand { get; }

    /// <summary>Gets a tile's edge, as designed: the view draws the board at the scale its layout allows.</summary>
    public double TileSize => Columns >= 5 ? BigTileSize : StandardTileSize;

    /// <summary>Gets the gap between tiles on screen (a little narrower on a 5×5 board).</summary>
    public double TileGap => Columns >= 5 ? BigTileGapSize : TileGapSize;

    /// <summary>Gets the board's edge on screen.</summary>
    public double BoardSize => (Columns * TileSize) + ((Columns - 1) * TileGap);

    /// <summary>Gets the letters' size on the tiles.</summary>
    public double TileFontSize => Math.Round(TileSize * 0.52);

    /// <summary>Gets the size of the mark a Lightning Rod's pick wears in its corner.</summary>
    public double RodMarkSize => Math.Round(TileSize * 0.34);

    /// <summary>Gets the run's title: the world's name, or "Endless".</summary>
    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    /// <summary>Gets where the run is: "Level 3 of 10", or the Endless wave.</summary>
    public string LevelText
    {
        get => _levelText;
        private set => SetProperty(ref _levelText, value);
    }

    /// <summary>Gets where the screen is in the run.</summary>
    public ArcadePhase Phase
    {
        get
        {
            return _phase;
        }

        private set
        {
            if (SetProperty(ref _phase, value))
            {
                OnPropertyChanged(nameof(IsPlaying));
                OnPropertyChanged(nameof(IsLevelComplete));
                OnPropertyChanged(nameof(IsLevelFailed));
                OnPropertyChanged(nameof(IsShopOpen));
                OnPropertyChanged(nameof(IsWorldCleared));
                OnPropertyChanged(nameof(IsEndlessOver));
                OnPropertyChanged(nameof(IsResultsOpen));
                OnPropertyChanged(nameof(IsResultCardOpen));
                OnPropertyChanged(nameof(IsTrophyStage));
                OnPropertyChanged(nameof(IsOverlayOpen));
                RaiseCommandStates();
            }
        }
    }

    /// <summary>Gets a value indicating whether a level or an Endless run is being played.</summary>
    public bool IsPlaying => Phase == ArcadePhase.Playing;

    /// <summary>Gets a value indicating whether the level-complete result shows.</summary>
    public bool IsLevelComplete => Phase == ArcadePhase.LevelComplete;

    /// <summary>Gets a value indicating whether the level-failed result shows.</summary>
    public bool IsLevelFailed => Phase == ArcadePhase.LevelFailed;

    /// <summary>Gets a value indicating whether the shop is open.</summary>
    public bool IsShopOpen => Phase == ArcadePhase.Shop;

    /// <summary>Gets a value indicating whether the world-cleared result shows.</summary>
    public bool IsWorldCleared => Phase == ArcadePhase.WorldCleared;

    /// <summary>Gets a value indicating whether the Endless result shows.</summary>
    public bool IsEndlessOver => Phase == ArcadePhase.EndlessOver;

    /// <summary>Gets a value indicating whether a result shows (any but the shop): the result card or the trophy stage.</summary>
    public bool IsResultsOpen => Phase is ArcadePhase.LevelComplete or ArcadePhase.LevelFailed or ArcadePhase.WorldCleared or ArcadePhase.EndlessOver;

    /// <summary>
    /// Gets the result's big moment, which opens the trophy stage in place of the result card: a world cleared, or a new
    /// best Endless score; <see langword="null"/> for every other result.
    /// </summary>
    public TrophyMoment? Trophy
    {
        get
        {
            return _trophy;
        }

        private set
        {
            if (SetProperty(ref _trophy, value))
            {
                OnPropertyChanged(nameof(IsTrophyStage));
                OnPropertyChanged(nameof(IsResultCardOpen));
                OnPropertyChanged(nameof(TrophyHeading));
            }
        }
    }

    /// <summary>Gets a value indicating whether the result shows on the trophy stage (a big moment).</summary>
    public bool IsTrophyStage => IsResultsOpen && _trophy is not null;

    /// <summary>Gets a value indicating whether the result shows on its card (no big moment).</summary>
    public bool IsResultCardOpen => IsResultsOpen && _trophy is null;

    /// <summary>Gets the trophy stage's heading, for example "Verdant Meadow Cleared!"; empty without a big moment.</summary>
    public string TrophyHeading => _trophy?.Heading ?? string.Empty;

    /// <summary>Gets the score on the trophy stage's medallion: the run's score for a world cleared, an Endless run's own.</summary>
    public string TrophyScoreText
    {
        get => _trophyScoreText;
        private set => SetProperty(ref _trophyScoreText, value);
    }

    /// <summary>Gets a value indicating whether anything covers the board (pause, a result, the shop or an intro card).</summary>
    public bool IsOverlayOpen => IsPaused || IsResultsOpen || IsShopOpen || IsIntroShowing;

    /// <summary>Gets a value indicating whether play is paused.</summary>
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
                RaiseCommandStates();
            }
        }
    }

    /// <summary>Gets a value indicating whether a trace is in progress.</summary>
    public bool IsDragging
    {
        get => _isDragging;
        private set => SetProperty(ref _isDragging, value);
    }

    /// <summary>Gets the letters of the trace in progress.</summary>
    public string CurrentWord
    {
        get => _currentWord;
        private set => SetProperty(ref _currentWord, value);
    }

    /// <summary>Gets the score.</summary>
    public int Score
    {
        get
        {
            return _score;
        }

        private set
        {
            if (SetProperty(ref _score, value))
            {
                OnPropertyChanged(nameof(ScoreText));
                OnPropertyChanged(nameof(StarsNow));
                OnPropertyChanged(nameof(Star1));
                OnPropertyChanged(nameof(Star2));
                OnPropertyChanged(nameof(Star3));
                OnPropertyChanged(nameof(ScoreProgress));
            }
        }
    }

    /// <summary>Gets the score as shown, such as "2,450".</summary>
    public string ScoreText => Score.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Gets the level's star scores, lowest (the target) first; empty in Endless.</summary>
    public IReadOnlyList<int> StarScores
    {
        get
        {
            return _starScores;
        }

        private set
        {
            if (SetProperty(ref _starScores, value))
            {
                OnPropertyChanged(nameof(TargetText));
                OnPropertyChanged(nameof(HasTarget));
                OnPropertyChanged(nameof(StarsNow));
                OnPropertyChanged(nameof(Star1));
                OnPropertyChanged(nameof(Star2));
                OnPropertyChanged(nameof(Star3));
                OnPropertyChanged(nameof(ScoreProgress));
            }
        }
    }

    /// <summary>Gets a value indicating whether the run has a target (a level does; Endless doesn't).</summary>
    public bool HasTarget => StarScores.Count > 0;

    /// <summary>Gets a value indicating whether the player can bank earned stars and leave this stage early.</summary>
    public bool CanFinishStage => CanPlay && HasTarget && Star1 && _session?.Boss is null;

    /// <summary>Gets the target as shown, such as "Target 1,800 · ★★ 2,600 · ★★★ 3,400".</summary>
    public string TargetText => HasTarget
        ? string.Create(CultureInfo.InvariantCulture, $"Target {StarScores[0]:N0}")
        : string.Empty;

    /// <summary>Gets the stars the score has earned so far.</summary>
    public int StarsNow => StarScores.Count(threshold => Score >= threshold);

    /// <summary>Gets a value indicating whether the first star is earned.</summary>
    public bool Star1 => StarsNow >= 1;

    /// <summary>Gets a value indicating whether the second star is earned.</summary>
    public bool Star2 => StarsNow >= 2;

    /// <summary>Gets a value indicating whether the third star is earned.</summary>
    public bool Star3 => StarsNow >= 3;

    /// <summary>Gets how far the score is toward three stars, from 0 to 1.</summary>
    public double ScoreProgress => HasTarget ? Math.Clamp(Score / (double)StarScores[^1], 0, 1) : 0;

    /// <summary>Gets the time left, such as "1:23".</summary>
    public string TimeText
    {
        get => _timeText;
        private set => SetProperty(ref _timeText, value);
    }

    /// <summary>Gets the time left as a share of the clock's start (or its maximum in Endless), from 0 to 1.</summary>
    public double TimeProgress
    {
        get => _timeProgress;
        private set => SetProperty(ref _timeProgress, value);
    }

    /// <summary>Gets a value indicating whether little time is left.</summary>
    public bool IsTimeLow
    {
        get => _isTimeLow;
        private set => SetProperty(ref _isTimeLow, value);
    }

    /// <summary>Gets a value indicating whether the clock is slowed.</summary>
    public bool IsSlowed
    {
        get
        {
            return _isSlowed;
        }

        private set
        {
            if (SetProperty(ref _isSlowed, value))
            {
                OnPropertyChanged(nameof(ClockStateText));
            }
        }
    }

    /// <summary>Gets a value indicating whether the clock is frozen.</summary>
    public bool IsFrozen
    {
        get
        {
            return _isFrozen;
        }

        private set
        {
            if (SetProperty(ref _isFrozen, value))
            {
                OnPropertyChanged(nameof(ClockStateText));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a Slow-mo is waiting out a freeze: its time runs once the clock moves again.
    /// </summary>
    public bool IsSlowWaiting
    {
        get
        {
            return _isSlowWaiting;
        }

        private set
        {
            if (SetProperty(ref _isSlowWaiting, value))
            {
                OnPropertyChanged(nameof(ClockStateText));
            }
        }
    }

    /// <summary>
    /// Gets the clock's state as shown: "Frozen" (with "Slow-mo waiting" beside it while a Slow-mo waits out the
    /// freeze), "Slowed" or nothing.
    /// </summary>
    public string ClockStateText
    {
        get
        {
            if (IsFrozen)
            {
                return IsSlowWaiting ? FrozenWithSlowWaiting : "Frozen";
            }

            return IsSlowed ? "Slowed" : string.Empty;
        }
    }

    /// <summary>Gets the combo multiplier as shown, such as "×1.75".</summary>
    public string ComboText
    {
        get => _comboText;
        private set => SetProperty(ref _comboText, value);
    }

    /// <summary>Gets how full the combo meter is, from 0 to 1.</summary>
    public double ComboFill
    {
        get => _comboFill;
        private set => SetProperty(ref _comboFill, value);
    }

    /// <summary>Gets the combo meter's heat.</summary>
    public ComboHeat ComboHeat
    {
        get
        {
            return _comboHeat;
        }

        private set
        {
            if (SetProperty(ref _comboHeat, value))
            {
                OnPropertyChanged(nameof(IsComboWarm));
                OnPropertyChanged(nameof(IsComboHot));
                OnPropertyChanged(nameof(ComboHeatText));
            }
        }
    }

    /// <summary>Gets a value indicating whether the combo is warm.</summary>
    public bool IsComboWarm => ComboHeat == ComboHeat.Warm;

    /// <summary>Gets a value indicating whether the combo is hot or white hot.</summary>
    public bool IsComboHot => ComboHeat is ComboHeat.Hot or ComboHeat.WhiteHot;

    /// <summary>Gets the combo's heat as shown.</summary>
    public string ComboHeatText => ComboHeat switch
    {
        ComboHeat.Warm => "Warm",
        ComboHeat.Hot => "Hot",
        ComboHeat.WhiteHot => "White Hot",
        _ => "Combo",
    };

    /// <summary>Gets a value indicating whether Fever is on.</summary>
    public bool IsFever
    {
        get => _isFever;
        private set => SetProperty(ref _isFever, value);
    }

    /// <summary>Gets Fever as shown, such as "Fever ×2 · 7 s".</summary>
    public string FeverText
    {
        get => _feverText;
        private set => SetProperty(ref _feverText, value);
    }

    /// <summary>Gets the coins: the wallet's, plus any tiles awarded in the level being played.</summary>
    public int Coins
    {
        get
        {
            return _coins;
        }

        private set
        {
            if (SetProperty(ref _coins, value))
            {
                OnPropertyChanged(nameof(CoinsText));
            }
        }
    }

    /// <summary>Gets the coins as shown.</summary>
    public string CoinsText => Coins.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Gets the material or reward shown with the current receipt.</summary>
    public string? FeedbackIcon { get => _feedbackIcon; private set => SetProperty(ref _feedbackIcon, value); }

    /// <summary>Gets the feedback line: the last word and its points, why a trace didn't count, or what a consumable did.</summary>
    public string FeedbackText
    {
        get => _feedbackText;
        private set => SetProperty(ref _feedbackText, value);
    }

    /// <summary>Gets a value indicating whether the feedback is good news.</summary>
    public bool IsFeedbackGood
    {
        get => _isFeedbackGood;
        private set => SetProperty(ref _isFeedbackGood, value);
    }

    /// <summary>Gets a value indicating whether the feedback is bad news.</summary>
    public bool IsFeedbackBad
    {
        get => _isFeedbackBad;
        private set => SetProperty(ref _isFeedbackBad, value);
    }

    /// <summary>Gets the result card's title.</summary>
    public string ResultTitle
    {
        get => _resultTitle;
        private set => SetProperty(ref _resultTitle, value);
    }

    /// <summary>Gets the stars the result shows.</summary>
    public int ResultStars
    {
        get
        {
            return _resultStars;
        }

        private set
        {
            if (SetProperty(ref _resultStars, value))
            {
                OnPropertyChanged(nameof(ResultStar1));
                OnPropertyChanged(nameof(ResultStar2));
                OnPropertyChanged(nameof(ResultStar3));
            }
        }
    }

    /// <summary>Gets a value indicating whether the result's first star is earned.</summary>
    public bool ResultStar1 => ResultStars >= 1;

    /// <summary>Gets a value indicating whether the result's second star is earned.</summary>
    public bool ResultStar2 => ResultStars >= 2;

    /// <summary>Gets a value indicating whether the result's third star is earned.</summary>
    public bool ResultStar3 => ResultStars >= 3;

    /// <summary>Gets the result's score line.</summary>
    public string ResultScoreText
    {
        get => _resultScoreText;
        private set => SetProperty(ref _resultScoreText, value);
    }

    /// <summary>Gets the result's detail line.</summary>
    public string ResultDetailText
    {
        get => _resultDetailText;
        private set => SetProperty(ref _resultDetailText, value);
    }

    /// <summary>Gets the result's coins line.</summary>
    public string ResultCoinsText
    {
        get
        {
            return _resultCoinsText;
        }

        private set
        {
            if (SetProperty(ref _resultCoinsText, value))
            {
                OnPropertyChanged(nameof(HasResultCoins));
            }
        }
    }

    /// <summary>Gets a value indicating whether the result paid coins: a result that paid none shows no coin row (n4).</summary>
    public bool HasResultCoins => _resultCoinsText.Length > 0;

    /// <summary>Gets the result's best line.</summary>
    public string ResultBestText
    {
        get => _resultBestText;
        private set => SetProperty(ref _resultBestText, value);
    }

    /// <summary>Gets the shop's last message: what was bought, or why it wasn't.</summary>
    public string ShopMessage
    {
        get => _shopMessage;
        private set => SetProperty(ref _shopMessage, value);
    }

    /// <summary>Gets a value indicating whether reduced motion is on for this level.</summary>
    public bool ReducedMotion
    {
        get => _reducedMotion;
        private set => SetProperty(ref _reducedMotion, value);
    }

    /// <summary>Gets the command that pauses play.</summary>
    public RelayCommand PauseCommand { get; }

    /// <summary>
    /// Gets the command Escape runs: the topmost layer first (an intro card closes), else pause; the pause menu acts only
    /// when nothing above it took the key.
    /// </summary>
    public RelayCommand EscapeCommand { get; }

    /// <summary>
    /// Gets the intro card showing now (a tile the player hasn't met, before the clock runs), or <see langword="null"/>.
    /// </summary>
    public IntroCardViewModel? Intro
    {
        get
        {
            return _intro;
        }

        private set
        {
            if (SetProperty(ref _intro, value))
            {
                OnPropertyChanged(nameof(IsIntroShowing));
                OnPropertyChanged(nameof(IsOverlayOpen));
                RaiseCommandStates();
            }
        }
    }

    /// <summary>Gets a value indicating whether an intro card shows.</summary>
    public bool IsIntroShowing => Intro is not null;

    /// <summary>Gets the command that resumes play.</summary>
    public RelayCommand ResumeCommand { get; }

    /// <summary>Gets the command that quits the run and goes back to the Arcade hub.</summary>
    public RelayCommand QuitCommand { get; }

    /// <summary>Gets the command that opens the settings from the pause menu.</summary>
    public RelayCommand SettingsCommand { get; }

    /// <summary>Gets the command to browse campaign entries.</summary>
    public RelayCommand JournalCommand { get; }

    /// <summary>Gets the command that goes from a cleared level to the shop.</summary>
    public RelayCommand ContinueCommand { get; }

    /// <summary>Gets the action to change bank slots between stages.</summary>
    public RelayCommand ShopLoadoutCommand { get; }

    /// <summary>Gets the paused discovery book for this world.</summary>
    public RelayCommand SpellbookCommand { get; }

    /// <summary>Gets the action that finishes an already-cleared score stage.</summary>
    public RelayCommand FinishStageCommand { get; }

    /// <summary>Gets the command that leaves the shop for the next level.</summary>
    public RelayCommand NextLevelCommand { get; }

    /// <summary>Gets the command that plays the same world or Endless again on a new seed.</summary>
    public RelayCommand RetryCommand { get; }

    /// <summary>
    /// Gets the command that goes back to the Arcade hub; from a cleared level's result or the shop, the run still open
    /// ends as quit and is recorded first, as quitting from pause does.
    /// </summary>
    public RelayCommand BackToArcadeCommand { get; }

    private bool CanPlay => IsPlaying && !IsPaused && !_isEnding && Intro is null && _session is { IsOver: false };

    private bool CanLeaveResult => !_disposed && !_isContinuing && !_leaving;

    /// <summary>
    /// Pauses a level in play when the window deactivates or is minimized, as the Pause button does but without its
    /// sound; a level already paused, or a screen between levels, is left alone.
    /// </summary>
    /// <returns><see langword="true"/> when the level paused.</returns>
    public bool PauseWhenInactive()
    {
        if (_isContinuing)
        {
            _pauseAfterContinue = true;
        }

        if (!PauseCommand.CanExecute(null))
        {
            return false;
        }

        Pause(playSound: false);
        return true;
    }

    /// <inheritdoc/>
    public void WindowActivated() => _pauseAfterContinue = false;

    /// <summary>
    /// Answers Escape, from the screen's own binding or the window: an intro card on top closes first; otherwise the
    /// pause menu opens, or closes with Resume. Between levels it does nothing, so Escape never ends a run.
    /// </summary>
    /// <returns><see langword="true"/> when a card closed or the level paused or resumed.</returns>
    public bool HandleEscape()
    {
        if (Intro is { } intro)
        {
            intro.CloseCommand.Execute(null);
            return true;
        }

        // Escape cancels a consumable's targeting and keeps it; it never opens the pause menu then.
        if (Targeting.IsActive)
        {
            Targeting.Cancel();
            return true;
        }

        return IEscapeHandler.Run(IsPaused ? ResumeCommand : PauseCommand);
    }

    /// <summary>
    /// Cancels a consumable's targeting and keeps it (a right click on the board).
    /// </summary>
    /// <returns><see langword="true"/> when targeting was canceled.</returns>
    public bool CancelTargeting()
    {
        if (!Targeting.IsActive)
        {
            return false;
        }

        Targeting.Cancel();
        return true;
    }

    /// <summary>
    /// Starts a trace on a tile; while a consumable is being targeted, picks the tile instead.
    /// </summary>
    /// <param name="tile">The tile.</param>
    public void BeginDragSelection(ArcadeTileViewModel tile)
    {
        if (Targeting.IsActive && tile is not null)
        {
            if (CanPlay && !tile.IsBursting && Targeting.Pick(tile.Position))
            {
                _audio.SoundEffects.Play(SoundEffect.TargetPick);
                LightTargets();
            }

            return;
        }

        _lastDug = null;
        if (CanPlay && tile is not null && TryDig(tile))
        {
            return;
        }

        if (!CanPlay || tile is null || tile.IsBlocked || tile.IsBursting)
        {
            return;
        }

        ClearSelection();
        IsDragging = true;
        AddToPath(tile);
    }

    /// <summary>
    /// Extends the trace to a tile next to its last one; going back onto the one before takes the last off.
    /// </summary>
    /// <param name="tile">The tile the pointer is over.</param>
    public void ExtendDragSelection(ArcadeTileViewModel tile)
    {
        if (!IsDragging || !CanPlay || tile is null || TryDig(tile) || tile.IsBlocked || tile.IsBursting || _path.Count == 0)
        {
            return;
        }

        if (tile.IsSelected && (tile.ModifierId != "echo" || _path.Count(selected => selected == tile) >= 2))
        {
            if (_path.Count >= 2 && ReferenceEquals(_path[^2], tile))
            {
                ArcadeTileViewModel removed = _path[^1];
                removed.IsSelected = false;
                _path.RemoveAt(_path.Count - 1);
                CurrentWord = TraceText();
                _effects.PathUpdated(PathIndices());
            }

            return;
        }

        if (_session!.Board.CanConnect(_path[^1].Position, tile.Position))
        {
            AddToPath(tile);
        }
    }

    /// <summary>Cancels an interrupted or keyboard-cleared trace without submitting it.</summary>
    public void CancelTrace()
    {
        IsDragging = false;
        ClearSelection();
    }

    /// <summary>
    /// Ends the trace and judges it.
    /// </summary>
    public void EndDragSelection()
    {
        if (!IsDragging)
        {
            return;
        }

        IsDragging = false;
        if (_path.Count >= MinimumSubmittedTiles && CanPlay)
        {
            Submit();
        }

        ClearSelection();
    }

    /// <summary>
    /// Publishes where each square is drawn in the board's effect layers, so effects raised by square land on it.
    /// </summary>
    /// <param name="layout">The squares' rectangles, row by row.</param>
    public void UpdateBoardLayout(FxBoardLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _boardLayout = layout;
        _effects.SetBoardLayout(layout);
    }

    /// <inheritdoc/>
    public async Task FlushForExitAsync()
    {
        _timer.Stop();
        await _endSave.ConfigureAwait(true);
        await _visitorSaves.ConfigureAwait(true);
        if (!_leaving)
        {
            _leaving = true;
            if (QuitRun() is { } quit)
            {
                await RecordQuitAsync(quit).ConfigureAwait(true);
            }
        }

        await _achievements.FlushAsync().ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _arcadeSounds.Stop();
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _effects.ClearEffects();

        // Packs still decoding for this game stop there, so they never hold up the next screen's.
        _closing.Cancel();
        _closing.Dispose();
        _packs?.Dispose();
        _packs = null;
        _nextPacks.Dispose();
        _visitorPacks.Dispose();
        _companionPacks.Dispose();

        // A run left without the pause menu's Quit (the game closing, or a screen opened over the pause replacing this
        // one) is quit all the same, and recorded as Quit records it.
        if (!_leaving && !_isEnding && QuitRun() is { } quit)
        {
            _ = RecordQuitAsync(quit);
        }
    }

    /// <summary>
    /// Gets the ids of everything a level brings: its tiles, weather, boss attacks and bonus goal.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The mechanics' ids.</returns>
    internal static IReadOnlyList<string> MechanicsOf(ArcadeLevelDefinition level)
    {
        List<string> mechanics = [.. ArcadeMechanics.Of(level.Spawns, level.Weather), .. ArcadeMechanics.OfBoss(level.Boss)];
        if (level.Goal != ArcadeBoardGoalKind.None)
        {
            mechanics.Add(GoalMechanic(level.Goal));
        }

        return mechanics;
    }

    /// <summary>
    /// Lets the play time since the last tick pass: the clock, the combo and Fever run, burst tiles leave, and the
    /// level or run ends when the time is up.
    /// </summary>
    /// <returns>A task that completes once the tick (and any ending) is processed.</returns>
    internal async Task OnClockTickAsync()
    {
        // An intro card holds the clock: no play time passes while the player reads it, nor while a wave's cards are read.
        if (_disposed || _leaving || _readingCards || IsPaused || !IsPlaying || _isEnding || _session is null || Intro is not null)
        {
            return;
        }

        TimeSpan elapsed = _time.GetElapsedTime(_lastTick);
        _lastTick = _time.GetTimestamp();
        if (elapsed <= TimeSpan.Zero)
        {
            return;
        }

        _playClock += elapsed;
        RemoveDueBursts();
        if (!_session.IsOver)
        {
            _onlineInput?.Advance(elapsed);
        }

        ArcadeTick tick = _session.Advance(elapsed);
        IReadOnlyList<string> firstEncounters = [.. tick.Visits.Where(notice => notice.Phase == VisitPhase.Approach).Select(notice => "visit-" + notice.Creature.Id)];
        IReadOnlyList<string>? waveArt = null;
        if (tick.WaveStarted is { } wave)
        {
            ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Wave {wave}: the clock runs faster"), good: false, bad: false);
            LevelText = string.Create(CultureInfo.InvariantCulture, $"Wave {wave}");
            var waveMechanics = WaveMechanics(_session.Rules, wave).ToList();
            if (_session.Goal is { } bonus)
            {
                waveMechanics.Add(GoalMechanic(bonus.Kind));
            }

            waveArt = [.. waveMechanics, .. _session.Board.Tiles.Where(tile => tile.Modifier is not null).Select(tile => tile.Modifier!.Id), .. _session.ActiveWeather.Select(WeatherKinds.IdOf)];
            firstEncounters = [.. firstEncounters, .. waveMechanics];
        }

        if ((tick.WaveStarted.HasValue || firstEncounters.Count > 0) && !await IntroduceWaveAsync(firstEncounters, waveArt).ConfigureAwait(true))
        {
            // Paused or quit while the wave's cards were read: the board and HUD still show what the session holds,
            // and the rest of this tick (its coins, its weather's notices, its one-shots) waits for the resume, as
            // pausing cleared the effects; its counters count at once.
            if (!_disposed && !_leaving)
            {
                _heldTick = tick;
                SyncBoard();
                UpdateHud();
            }

            await ReportSafelyAsync(TickEvents(tick)).ConfigureAwait(true);
            return;
        }

        ShowTick(tick);
        if (tick.VisitChanged || tick.Effects.Any(effect => effect.Applied) || tick.Weather.Count > 0 || tick.Boss.Count > 0)
        {
            await ReportSafelyAsync(TickEvents(tick)).ConfigureAwait(true);
        }

        UpdateHud();
        _boss?.Update();
        AnnounceCountdown();
        if (_session.IsOver)
        {
            await EndSessionAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Moves the eclipse light or channel readout with pointer and keyboard focus.</summary>
    /// <param name="tile">The inspected tile, or null after leaving the board.</param>
    internal void InspectTile(ArcadeTileViewModel? tile)
    {
        if (ReferenceEquals(_inspected, tile))
        {
            return;
        }

        _inspected?.Inspect(false);
        _inspected = tile;
        tile?.Inspect(true);
        OnPropertyChanged(nameof(BoardNotice));
        if (_session?.ActiveWeather.Contains(WeatherKind.Eclipse) == true)
        {
            SyncBoard();
        }
    }

    /// <summary>Formats the bank changes caused by one trace.</summary>
    /// <param name="effects">Effects resolved for the word.</param>
    /// <returns>One awarded quantity per tool.</returns>
    internal string ChargedText(IReadOnlyList<AppliedModifierEffect> effects)
    {
        var charges = effects.Where(effect => effect.Applied).Select(effect => effect.Effect)
            .OfType<ConsumableChargedEffect>()
            .CountBy(charged => charged.ConsumableId, StringComparer.Ordinal);
        return string.Concat(charges.Select(charge =>
        {
            string name = _economy.Economy.TryFind(charge.Key, out ConsumableDefinition? tool) ? tool.Name : charge.Key;
            return $" · +{charge.Value} {name}";
        }));
    }

    // What a word did to the boss, in its feedback: a bonk, an interrupted breath, phase 2, the defeat.
    private static string BossText(BossHit? hit) => hit switch
    {
        null => string.Empty,
        { Defeated: true } => " · Boss beaten!",
        { Spotted: true } => " · Spotted! No pounce",
        { Interrupted: true } => " · Breath interrupted!",
        { Bonks: > 0 } => " · Bonk!",
        { EnteredPhaseTwo: true } => " · It's enraged!",
        _ => string.Empty,
    };

    // A result's coins, "+12 coins"; empty when it paid none, so no "+0 coins" row shows (n4).
    private static IReadOnlyList<string> WaveMechanics(ArcadeSessionRules rules, int wave) => ArcadeMechanics.Of(rules.SpawnsFor(wave), rules.WeatherFor(wave));

    private static string GoalMechanic(ArcadeBoardGoalKind goal) => goal == ArcadeBoardGoalKind.GoldenWord ? "golden-word" : "light-board";

    private static string CoinsEarned(int coins) =>
        coins > 0 ? string.Create(CultureInfo.InvariantCulture, $"+{coins} coins") : string.Empty;

    private static string FormatTime(TimeSpan time)
    {
        int seconds = (int)Math.Ceiling(Math.Max(0, time.TotalSeconds));
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    // Each consumable plays its own cue as it is used; the Hint keeps the hint chime.
    private static SoundEffect UseSound(ConsumableKind kind) => kind switch
    {
        ConsumableKind.SlowMo => SoundEffect.SlowMoUsed,
        ConsumableKind.ClockFreeze => SoundEffect.ClockFreezeUsed,
        ConsumableKind.AddTime => SoundEffect.AddTimeUsed,
        ConsumableKind.Shake => SoundEffect.ShakeUsed,
        ConsumableKind.MeltIce => SoundEffect.TorchUsed,
        ConsumableKind.CutVines => SoundEffect.ShearsUsed,
        ConsumableKind.DefuseBombs => SoundEffect.DefuseUsed,
        ConsumableKind.DrainWater => SoundEffect.PumpUsed,
        ConsumableKind.Anchor => SoundEffect.AnchorUsed,
        ConsumableKind.Wild => SoundEffect.WildUsed,
        ConsumableKind.Swap => SoundEffect.SwapUsed,
        ConsumableKind.Hammer => SoundEffect.HammerUsed,
        ConsumableKind.LightningRod => SoundEffect.LightningRodUsed,
        _ => SoundEffect.HintChime,
    };

    private static SoundEffect SoundFor(string word)
    {
        if (word.Length >= 8)
        {
            return SoundEffect.WordValidEpic;
        }

        return word.Length >= 6 ? SoundEffect.WordValidLong : SoundEffect.WordValid;
    }

    private static TimeSpan BurstTimeFor(bool reducedMotion, bool reveals)
    {
        if (reducedMotion)
        {
            return ReducedMotionBurstTime;
        }

        return reveals ? RevealTime : BurstTime;
    }

    // The tiles a targeted consumable can take now, each by its id on its square, so a pick follows its tile.
    private static ArcadeTarget[] Targets(ArcadeSession session, ConsumableKind kind) =>
        [.. ConsumableTarget.Candidates(session, kind).Select(square => new ArcadeTarget(session.Board.TileAt(square).Id, square))];

    private static string? RewardIcon(ArcadeWordResult result)
    {
        if (result.UsedModifiers.Count(tile => tile.ModifierId == "glyph") >= 3)
        {
            return "extra_vault";
        }

        if (result.UsedModifiers.Any(tile => tile.ModifierId == "pinata") && result.Effects.Any(e => e.Effect is CoinsEffect))
        {
            return "extra_candy";
        }

        string? material = result.Effects.Select(e => e.Effect).OfType<AdventureActionEffect>().FirstOrDefault()?.Id;
        return AdventureTile.All.Any(tile => tile.Id == material) ? "extra_" + material : null;
    }

    // Why a targeted consumable is refused with nothing to pick.
    private static string NothingToPickText(ConsumableKind kind) => kind switch
    {
        ConsumableKind.Hammer => "No Ash, stone or ice to smash",
        ConsumableKind.Wild => "No plain tile to make wild",
        ConsumableKind.LightningRod => "No plain tile for the storm",
        _ => "No tiles to pick",
    };

    // Why a clearing consumable is refused, and kept: there is nothing on the board for it.
    private static string NothingToClearText(ConsumableKind kind) => kind switch
    {
        ConsumableKind.Shield => "No dragon or meteors to guard against here",
        ConsumableKind.Remote => "No Retro TV needs retuning",
        ConsumableKind.Brace => "No earthquake is approaching",
        ConsumableKind.Vacuum => "No sand or fog to clear",
        ConsumableKind.MeltIce => "No ice to melt",
        ConsumableKind.CutVines => "No vines to cut",
        ConsumableKind.DefuseBombs => "No bombs to defuse",
        ConsumableKind.DrainWater => "No water to drain",
        _ => "Nothing to clear",
    };

    private void OnTimerTick(object? sender, EventArgs e) => _ = OnClockTickAsync();

    private async Task StartAsync()
    {
        await _economy.LoadAsync().ConfigureAwait(true);
        Coins = _economy.Wallet.Coins;
        ArcadeLaunchRequest request = _request;
        if (request.Mode == ArcadeMode.Endless)
        {
            await StartEndlessAsync(request.Seed).ConfigureAwait(true);
            return;
        }

        _world = request.Challenge?.World ?? _progress.Catalog.GetWorld(request.WorldId ?? string.Empty);
        _run = ArcadeRun.Start(_world, request.Seed, _progress.Catalog.Tuning);
        _runStartedUtc = _time.GetUtcNow().UtcDateTime;
        _runExplosions = 0;
        await StartLevelAsync().ConfigureAwait(true);
    }

    // Starts a run or its next level. One that can't start takes the player back to the Arcade, never leaves them waiting
    // on a board that won't come.
    private async Task StartSafelyAsync(Func<Task> start)
    {
        try
        {
            await start().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't start the Arcade run");
            await Task.Yield();
            if (!_disposed)
            {
                _navigation.NavigateTo<ArcadeHubViewModel>();
            }
        }
    }

    private async Task StartLevelAsync()
    {
        if (_run is null || _run.IsOver)
        {
            return;
        }

        Phase = ArcadePhase.Loading;
        ShowFeedback("Get ready…", good: false, bad: false);
        if (_onlineInput is not null && _rankedStagesStarted++ > 0)
        {
            _onlineInput.NextStage();
        }

        IReadOnlyList<string> mechanics = MechanicsOf(_run.Level);
        if (_request.Challenge is { } challenge)
        {
            Look = LookContext.ArcadeWorld(challenge.Scenes[_run.LevelNumber - 1].LookId);
            _looks?.Show(Look);
        }

        _shareText = null;
        OnPropertyChanged(nameof(CanShareChallenge));
        await TakePacksAsync(mechanics).ConfigureAwait(true);
        if (_disposed || _leaving)
        {
            return;
        }

        ArcadeSession session = _run.StartLevel(_dictionary, _solver, charger: HasLoadout ? _economy : null);
        Title = _request.Challenge?.Scenes[_run.LevelNumber - 1].Name ?? _run.World.Name;
        OnPropertyChanged(nameof(WeeklyTargets));
        string stageLabel = _request.Challenge?.World.Name ?? "Level";
        LevelText = string.Create(CultureInfo.InvariantCulture, $"{stageLabel} {_run.LevelNumber} of {_run.World.Levels.Count}");
        StarScores = _run.Level.StarScores;
        Show(session);
        ShowBoss(session);
        string opening = session.Boss is { } fight
            ? string.Create(CultureInfo.InvariantCulture, $"Beat the {fight.Boss.Name} before time runs out")
            : string.Create(CultureInfo.InvariantCulture, $"Reach {_run.Level.Target:N0} to clear the level");
        ShowFeedback(opening, good: false, bad: false);
        if (HasLoadout)
        {
            await LoadSlotsAsync().ConfigureAwait(true);
        }

        await BeginAfterIntrosAsync(mechanics).ConfigureAwait(true);
    }

    private async Task StartEndlessAsync(BoardSeed seed)
    {
        ArcadeCatalog catalog = _progress.Catalog;
        _world = null;
        _run = null;
        _runStartedUtc = _time.GetUtcNow().UtcDateTime;
        Title = _onlineInput is null ? "Endless" : "Ranked Endless";
        LevelText = "Wave 1";
        StarScores = [];
        _runExplosions = 0;
        var rules = ArcadeSessionRules.ForEndless(catalog.Endless, catalog.Tuning);
        await TakePacksAsync(WaveMechanics(rules, 1)).ConfigureAwait(true);
        if (_disposed || _leaving)
        {
            return;
        }

        Show(new ArcadeSession(rules, seed, _dictionary, _solver, charger: HasLoadout ? _economy : null));
        _ = PrepareNextPacksAsync(WaveMechanics(rules, 2));
        ShowFeedback("Words add time. Every wave the clock runs faster.", good: false, bad: false);
        if (HasLoadout)
        {
            await LoadSlotsAsync().ConfigureAwait(true);
        }

        await BeginAfterIntrosAsync(ArcadeMechanics.Of(catalog.Endless.Spawns, rules.WeatherFor(1))).ConfigureAwait(true);
    }

    private void Show(ArcadeSession session)
    {
        _arcadeSounds.Reset();
        _inspected = null;
        _session = session;
        _visitorStage = Guid.NewGuid();
        _iceThawed = 0;
        _ = TakeVisitorArtAsync(_companionPacks, session.Companion?.Next);
        _experiencedWeather.Clear();
        _journeyDay = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        PrepareVisitor(session.Visits?.Next);
        ShowBoss(null);
        _bursting.Clear();
        _byId.Clear();
        _path.Clear();
        _playClock = TimeSpan.Zero;
        _lastWarnedSecond = int.MaxValue;
        _heldTick = null;
        Targeting.Stop();
        ReducedMotion = _effectsSettings.ReducedMotion;
        Weather.Clear();
        Rows = session.Board.Rows;
        Columns = session.Board.Columns;
        OnPropertyChanged(nameof(TileSize));
        OnPropertyChanged(nameof(BoardSize));
        OnPropertyChanged(nameof(TileFontSize));
        OnPropertyChanged(nameof(RodMarkSize));
        Tiles.Clear();
        double step = TileSize + TileGap;
        foreach (TilePosition square in session.Board.Positions)
        {
            var tile = new ArcadeTileViewModel(session.Board.TileAt(square), square, step, tiles: session.Rules.Tuning.Tiles);
            _byId[tile.Id] = tile;
            Tiles.Add(tile);
        }

        Score = 0;
        CurrentWord = string.Empty;
        OnPropertyChanged(nameof(Seed));
        OnPropertyChanged(nameof(Session));
        UpdateHud();
    }

    private void Begin()
    {
        if (_disposed || _session is null)
        {
            return;
        }

        Trophy = null;
        Phase = ArcadePhase.Playing;
        IsPaused = false;
        _lastTick = _time.GetTimestamp();
        _audio.SoundEffects.Play(SoundEffect.RoundStart);
        _arcadeSounds.Update(_session);
        RefreshSlots();
        _timer.Start();
    }

    private async Task LoadSlotsAsync()
    {
        ArcadeEconomy economy = _economy.Economy;
        IReadOnlyList<string?> loadout = ConsumableLoadout.Fill(_economy.Loadout, _economy.Bank, economy);
        for (int i = 0; i < Slots.Count; i++)
        {
            string? id = i < loadout.Count ? loadout[i] : null;
            ConsumableDefinition? consumable = id is not null && economy.TryFind(id, out ConsumableDefinition? found) ? found : null;
            Slots[i].Fill(consumable, consumable is null ? 0 : _economy.Bank.CountOf(consumable.Id));
        }

        try
        {
            OnPropertyChanged(nameof(HasEquippedSlots));
            await _economy.RememberLoadoutAsync(loadout).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save the Arcade loadout");
        }
    }

    private void RefreshSlots()
    {
        foreach (ArcadeSlotViewModel slot in Slots)
        {
            if (slot.Consumable is { } consumable)
            {
                slot.Fill(consumable, _economy.Bank.CountOf(consumable.Id));
            }

            slot.SetAvailable(CanPlay);
        }
    }

    private void AddToPath(ArcadeTileViewModel tile)
    {
        tile.IsSelected = true;
        _path.Add(tile);
        CurrentWord = TraceText();
        _effects.TileSelected(IndexOf(tile.Position));
        _effects.PathUpdated(PathIndices());
        _audio.SoundEffects.Play(SoundEffect.TileClick);
    }

    private void ClearSelection()
    {
        foreach (ArcadeTileViewModel tile in _path)
        {
            tile.IsSelected = false;
        }

        _path.Clear();
        CurrentWord = string.Empty;
        _effects.PathUpdated(Array.Empty<int>());
    }

    private string TraceText() => string.Concat(_path.Select(tile => tile.Letter));

    private int IndexOf(TilePosition square) => (square.Row * Columns) + square.Column;

    private int[] PathIndices() => [.. _path.Select(tile => IndexOf(tile.Position))];

    private void Submit()
    {
        ArcadeSession session = _session!;
        int[] indices = PathIndices();
        TilePosition[] path = [.. _path.Select(tile => tile.Position)];
        bool bankWasFull = ArcadeEvents.IsBankFull(_economy.Economy, _economy.Bank);
        _onlineInput?.Word(path, session.Board.Columns);
        ArcadeWordResult result = session.Submit(path);
        switch (result.Status)
        {
            case ArcadeWordStatus.Valid:
                Accept(result, indices, bankWasFull);
                break;
            case ArcadeWordStatus.NotAWord:
                Reject(indices, string.Create(CultureInfo.InvariantCulture, $"{result.Word} isn't a word"));
                break;
            case ArcadeWordStatus.AlreadyFound:
                Reject(indices, string.Create(CultureInfo.InvariantCulture, $"{result.Word} was found already"));
                break;
            case ArcadeWordStatus.TooShort:
                Reject(indices, string.Create(CultureInfo.InvariantCulture, $"Words need {session.Rules.MinimumWordLength} letters or more"));
                break;
            case ArcadeWordStatus.Rejected:
                Reject(indices, "Trace tiles that touch, each once");
                break;
            default:
                break;
        }

        UpdateHud();
    }

    // A Gem's charge may fill the bank's last stack: bankWasFull is how the bank stood before the word.
    private void Accept(ArcadeWordResult result, int[] indices, bool bankWasFull)
    {
        _arcadeSounds.Word(result, BossStatus?.BossId);
        PresentVisits(result.Visits, announce: false);
        string spellNote = string.Empty;
        if (result.Spell is { } cast)
        {
            spellNote = $" · {cast.Message}";
            if (!ReducedMotion && indices.Length > 0)
            {
                _effects.TilesRevealed(new[] { indices[^1] });
                string flourish = cast.Element switch
                {
                    "Nature" => FxPresetIds.VineLeaves,
                    "Air" => FxPresetIds.GustLeaves,
                    "Frost" => FxPresetIds.FrostCrust,
                    "Water" or "Drain" => FxPresetIds.TimeRipple,
                    "Blast" => FxPresetIds.BombBlast,
                    _ => FxPresetIds.CoinSparkle,
                };
                PlayParticles(flourish, result.Path[^1]);
            }

            if (cast.FirstOnBoard)
            {
                IntroCard page = IntroCardCatalog.Default.Cards.First(card => card.Name == cast.Word && card.Id.StartsWith("spell-", StringComparison.Ordinal));
                _visitorSaves = RememberSpellAsync(_visitorSaves, page.Id, _world?.Id ?? "endless");
            }

            if (cast.Countered)
            {
                _ = ReportSafelyAsync([new ArcadeCounterEvent("spells.counters", Core.Achievements.CounterKind.Total, 1)]);
            }

            if (cast.Element is "Fire" or "Water" or "Nature" or "Air" && _spellElements.Add(cast.Element) && _spellElements.Count == 4)
            {
                _ = ReportSafelyAsync([new ArcadeCounterEvent("spells.elementalist-runs", Core.Achievements.CounterKind.Total, 1)]);
            }

            _audio.SoundEffects.Play(cast.Element switch
            {
                "Fire" => SoundEffect.IceMelt,
                "Water" or "Drain" => SoundEffect.FloodDrain,
                "Nature" => SoundEffect.VineCut,
                "Air" => SoundEffect.WindGust,
                "Frost" => SoundEffect.ClockFreezeUsed,
                _ => SoundEffect.GemCharge,
            });
        }

        int points = result.PointsAwarded;
        string time = result.TimeAdded != TimeSpan.Zero
            ? string.Create(CultureInfo.InvariantCulture, $" · {result.TimeAdded.TotalSeconds:+0.#;-0.#} s")
            : string.Empty;
        string fever = result.FeverStarted ? " · Fever!" : string.Empty;
        string charged = ChargedText(result.Effects);
        string rewards = string.Join(" · ", result.Visits.Where(notice => notice.Points > 0 || notice.Relics > 0 || notice.Charge).Select(VisitReward));
        if (rewards.Length > 0)
        {
            charged += " · " + rewards;
        }

        if (result.Effects.Any(effect => effect.Effect is AdventureActionEffect { Id: "constellation" }))
        {
            charged += " · Constellation!";
            if (!ReducedMotion && _session is { } session)
            {
                int[] stars = [.. result.UsedModifiers.Where(tile => tile.ModifierId == "star").Select(tile => (tile.Position.Row * session.Board.Columns) + tile.Position.Column)];
                _effects.HintTrail(stars);
            }
        }

        if (result.Effects.Any(effect => effect.Effect is AdventureActionEffect { Id: "path-opened" }))
        {
            charged += " · A path opened";
        }

        if (result.EscapedBoulder)
        {
            charged += " · Boulder escaped!";
        }

        if (result.Score is { EventMultiplier: > 1 } sky)
        {
            charged += $" · Sky bonus ×{sky.EventMultiplier}";
        }

        string goalNote = result.CompletedGoal switch
        {
            ArcadeBoardGoalKind.GoldenWord => " · Golden Word!",
            ArcadeBoardGoalKind.LightBoard => " · Board lit!",
            _ => string.Empty,
        };
        ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"{result.Word} +{points:N0}{goalNote}{time}{fever}{charged}{spellNote}{BossText(result.Boss)}"), good: true, bad: false);
        FeedbackIcon = result.EscapedBoulder ? "extra_boulder_run" : RewardIcon(result);
        if (result.Boss is { } hit)
        {
            _boss?.Hit(hit);
        }

        _effects.WordAccepted(indices, result.Word.Length, points);
        _effects.ScorePopped(indices[^1], string.Create(CultureInfo.InvariantCulture, $"+{points:N0}"));
        _audio.SoundEffects.Play(result.CompletedGoal == ArcadeBoardGoalKind.None ? SoundFor(result.Word) : SoundEffect.BoardCleared);
        if (result.CompletedGoal != ArcadeBoardGoalKind.None && !ReducedMotion && WeatherArea() is { } board)
        {
            _effects.PresetPlayed(FxPresetIds.CoinSparkle, board);
            float size = (float)TileSize;
            _effects.SpriteSwept("coin_collect", new FxRect(board.X, board.Y, size, size), new FxRect(board.X + board.Width - size, board.Y + board.Height - size, size, size));
        }

        var revealed = new Dictionary<int, char>();
        foreach (UsedModifier used in result.UsedModifiers)
        {
            if (used.Letter is { } letter)
            {
                revealed[used.TileId] = letter;
            }

            if (ArcadeTileArt.Used(used.ModifierId) is { } sheet)
            {
                PlaySprite(sheet, used.Position);
            }
        }

        PlayModifierEffects(result.Effects);
        PlayTileEffects(result.Effects);
        Report([
            .. ArcadeEvents.ForEffects(result.Effects, _session!.Rules.Tuning.Tiles),
            .. ArcadeEvents.ForWord(result, _session.Rules.Tuning.Tiles),
            .. ArcadeEvents.ForBank(spent: 0, bankWasFull, ArcadeEvents.IsBankFull(_economy.Economy, _economy.Bank)),
        ]);
        if (charged.Length > 0)
        {
            // The word doesn't wait for the save; each Gem's save follows the last, and the level's end waits for them.
            _chargeSaves = SaveChargesAsync(_chargeSaves);
        }

        ApplyCascade(result.Cascade, revealed);
    }

    // The one-shots of the board's tiles changing: the last layer of ice shatters, a vine is cut, a bomb explodes (with
    // its blast's shake and hit-stop, none under reduced motion), a burning tile turns to Ash, a lightning chain strikes
    // the tiles it reaches, and a weather event lands its frost, lava bombs and strikes.
    private void PlayTileEffects(IReadOnlyList<AppliedModifierEffect> effects)
    {
        _arcadeSounds.Effects(effects, _session!.Rules.Tuning.Tiles);
        foreach (AppliedModifierEffect applied in effects.Where(effect => effect.Applied))
        {
            switch (applied.Effect)
            {
                case ClearModifierEffect when ArcadeTileArt.Cleared(applied.ModifierId) is { } sheet:
                    PlaySprite(sheet, applied.Source);
                    PlayParticles(ArcadeTileArt.Scattered(applied.ModifierId), applied.Source);
                    break;
                case BombExplodedEffect blast:
                    if (!ReducedMotion && Geometry?.TileRect(blast.Position) is { } rect)
                    {
                        _effects.PresetPlayed(FxPresetIds.BombBlast, rect);
                    }

                    ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Boom! −{_session.Rules.Tuning.Tiles.BombPenalty.TotalSeconds:0} s"), good: false, bad: true);
                    break;
                case BurstEffect burst when ArcadeTileArt.Burst(applied.ModifierId) is { } sheet:
                    PlaySprite(sheet, burst.Position);
                    break;
                case PlaceModifierEffect placed when WeatherKinds.TryParseSource(applied.ModifierId, out WeatherKind kind) && ArcadeTileArt.Landed(kind) is { } sheet:
                    PlaySprite(sheet, placed.Position);
                    if (kind == WeatherKind.Eruption)
                    {
                        TimeSpan flight = !ReducedMotion && _sprites?.TryGet(sheet, out _) == true
                            ? _sprites.Timeline(sheet, SpriteClip.Once, false).Duration
                            : TimeSpan.Zero;
                        _arcadeSounds.LavaBomb(_playClock, flight);
                    }

                    break;
                case PlaceModifierEffect stolen when ArcadeTileArt.Placed(stolen.ModifierId) is { } sheet:
                    PlaySprite(sheet, stolen.Position);
                    break;
                case ChangeFaceEffect turned when applied.ModifierId == WeatherKinds.SourceOf(WeatherKind.WindGust):
                    PlayParticles(FxPresetIds.GustLeaves, turned.Position);
                    break;
                case ChainBrokenEffect broke:
                    PlaySprite(ArcadeTileArt.ChainBreak, broke.Position);
                    break;
                case TileFadedEffect faded:
                    PlayParticles(FxPresetIds.FadeWisps, faded.Position);
                    break;
                default:
                    break;
            }
        }
    }

    // A tile's particles (a cut vine's leaves, a gust's), none under reduced motion.
    private void PlayParticles(string? presetId, TilePosition square)
    {
        if (presetId is not null && !ReducedMotion && Geometry?.TileRect(square) is { } rect)
        {
            _effects.PresetPlayed(presetId, rect);
        }
    }

    // A tick on the screen: the coins its tiles paid fly, its weather's notices show, and its tiles' one-shots play. The
    // board is redrawn when the tick changed it; otherwise its bombs are, as their fuses run short with play time alone.
    // A tick that changed a letter or blocked a tile put the lit hint out; its tiles go dark with it.
    private void ShowTick(ArcadeTick tick)
    {
        ArcadeSession session = _session!;
        _arcadeSounds.Tick(tick, session);
        if (CanPlay)
        {
            _arcadeSounds.Update(session);
            _arcadeSounds.PlayDue(_playClock);
        }

        PlayModifierEffects(tick.Effects);
        if (tick.Effects.Any(effect => effect.Effect is AdventureActionEffect { Id: "path-opened" }))
        {
            ShowFeedback("A path opened through the hazards", good: true, bad: false);
        }

        Weather.Apply(tick.Weather, session.WeatherTime, WeatherArea());
        _boss?.Apply(tick.Boss);
        if (tick.Boss.LastOrDefault(notice => notice.Stolen is not null)?.Stolen is { } stolen)
        {
            ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"The Wizard stole {stolen.Word} · −{stolen.Points:N0}"), good: false, bad: true);
        }

        ObserveWeather(tick.Weather);

        PresentVisits(tick.Visits);
        if (tick.VisitChanged && session.Visits is { Creature: null, HasResidualEffects: false } resting)
        {
            PrepareVisitor(resting.Next);
        }

        if (tick.VisitChanged || tick.Effects.Any(effect => effect.Applied) || tick.Weather.Count > 0 || tick.Boss.Count > 0)
        {
            // A board turn moves every tile; the screen slides each from where it was. Spinners flip as they turn. Both
            // come from the tick itself, by tile id (a spinner's turn names the square it was on then, which a board turn
            // later in the same tick may have moved), so a tick held over a wave's cards, whose board the screen already
            // shows, still plays them on the resume.
            PlayTileEffects(tick.Effects);
            SyncBoard();
            int[] flipped = [
                .. tick.Effects
                    .Where(effect => effect.Applied && effect.ModifierId == SpinnerModifier.ModifierId && effect.Effect is ChangeFaceEffect && effect.TileId is not null)
                    .Select(effect => effect.TileId!.Value)
                    .Distinct()
            ];

            // A word in hand shows the tiles as the board shows them now: a spinner that turned under the trace shows its
            // new face, which the submission reads; a tile that faded shows "?" (one "?" for any face, Qu included, so the
            // fade gives nothing away), while the submission still reads its face.
            if (_path.Count > 0)
            {
                CurrentWord = TraceText();
            }

            TileMove[] moves = [
                .. tick.Moves
                    .GroupBy(move => move.TileId)
                    .Select(group => new TileMove(group.Key, group.First().From, group.Last().To))
                    .Where(move => move.From != move.To)
            ];
            if (moves.Length > 0 || flipped.Length > 0)
            {
                TileMovesPlayed?.Invoke(this, new ArcadeTileMovesEventArgs(moves, flipped));
            }
        }
        else
        {
            SyncFuses();
        }

        if (session.LitHint is null && Tiles.Any(tile => tile.IsHinted))
        {
            ClearHints();
        }
    }

    // A tick's counter events: its tiles' (bombs defused, chains, drains) and its explosions'.
    private List<ArcadeCounterEvent> TickEvents(ArcadeTick tick) =>
        [.. ArcadeEvents.ForEffects(tick.Effects, _session!.Rules.Tuning.Tiles), .. CountExplosions(tick.Effects)];

    // A tick's explosions count toward the run's: its ninth survived counts for Nine Lives.
    private List<ArcadeCounterEvent> CountExplosions(IReadOnlyList<AppliedModifierEffect> effects)
    {
        List<ArcadeCounterEvent> events = [];
        foreach (AppliedModifierEffect applied in effects)
        {
            if (applied.Applied && applied.Effect is BombExplodedEffect)
            {
                _runExplosions++;
                events.AddRange(ArcadeEvents.ForExplosions(_runExplosions, _session!.Rules.Tuning.Tiles));
            }
        }

        return events;
    }

    // Where the weather's particles fall: the board and a tile's margin round it, in the board's effects layers'
    // coordinates (the layer under the letters draws them, so no raindrop or snowflake ever crosses a letter).
    private FxRect? WeatherArea()
    {
        if (_boardLayout.Tiles.Length != Rows * Columns || _boardLayout.Tiles.Length == 0)
        {
            return null;
        }

        FxRect first = _boardLayout.Tiles[0];
        FxRect last = _boardLayout.Tiles[^1];
        float margin = first.Width;
        return new FxRect(first.X - margin, first.Y - margin, last.Right - first.X + (2 * margin), last.Bottom - first.Y + (2 * margin));
    }

    // A Gem charged the bank at once; it is saved after the Gem saves before it, and the slots show the new count. A
    // save that fails (the economy has tried it twice) says so; the charge stays in the bank, and the economy keeps it
    // through a reload until a later save writes it.
    private async Task SaveChargesAsync(Task previous)
    {
        await previous.ConfigureAwait(true);
        try
        {
            await _economy.SaveAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save a Gem's consumable");
            if (!_disposed)
            {
                ShowFeedback(BankNotSavedText, good: false, bad: true);
            }
        }

        RefreshSlots();
    }

    private void Reject(int[] indices, string why)
    {
        ShowFeedback(why, good: false, bad: true);
        _effects.WordRejected(indices);
        _audio.SoundEffects.Play(SoundEffect.WordInvalid);
    }

    private void PlaySprite(string sheet, TilePosition square)
    {
        if (Geometry?.TileRect(square) is { } rect)
        {
            _effects.SpritePlayed(sheet, rect);
        }
    }

    private void PlayModifierEffects(IReadOnlyList<AppliedModifierEffect> effects)
    {
        foreach (AdventureActionEffect action in effects.Where(effect => effect.Applied).Select(effect => effect.Effect).OfType<AdventureActionEffect>())
        {
            string preset = action.Id switch
            {
                "stone" or "icicle" or "ice-cleared" => FxPresetIds.FrostCrust,
                "seed" or "blossom" => FxPresetIds.VineLeaves,
                _ => FxPresetIds.CoinSparkle,
            };
            PlayParticles(preset, action.Position);
        }

        foreach (string id in effects.Where(effect => effect.Applied).Select(effect => effect.Effect).OfType<AdventureActionEffect>().Select(action => action.Id).Distinct(StringComparer.Ordinal))
        {
            SoundEffect cue = id switch
            {
                "stone" or "icicle" => SoundEffect.IceCrack,
                "mimic" => SoundEffect.ChainBreak,
                "seed" or "blossom" or "egg" => SoundEffect.VisitFairyAct,
                "pinata" => SoundEffect.BoardCleared,
                _ => SoundEffect.CipherReveal,
            };
            _audio.SoundEffects.Play(cue);
        }

        foreach (AppliedModifierEffect applied in effects)
        {
            if (applied.Applied && applied.Effect is CoinsEffect coins && Geometry is { } geometry
                && geometry.TileRect(applied.Source) is { } from && geometry.CoinCounter is { } counter)
            {
                _effects.CoinsFlown(from, counter, coins.Coins);
                TimeSpan delay = TimeSpan.Zero;
                if (!ReducedMotion && _sprites is { } sprites && sprites.TryGet(FxSpriteNames.CoinCollect, out _))
                {
                    delay = sprites.Timeline(FxSpriteNames.CoinCollect, SpriteClip.Once, false).MarkerTime(SpriteMarkers.Release) ?? TimeSpan.Zero;
                }

                _arcadeSounds.FlyCoins(_playClock + delay, coins.Coins, ReducedMotion);
            }
        }
    }

    private void ApplyCascade(CascadeResult cascade, Dictionary<int, char> revealed)
    {
        ArcadeSession session = _session!;
        ClearHints();
        foreach (int id in cascade.Burst.Select(burst => burst.TileId))
        {
            if (!_byId.Remove(id, out ArcadeTileViewModel? tile))
            {
                continue;
            }

            bool reveals = revealed.TryGetValue(id, out char letter);
            tile.Burst(reveals ? letter : null);
            _bursting.Add((tile, _playClock + BurstTimeFor(ReducedMotion, reveals)));
        }

        double step = TileSize + TileGap;
        foreach (TilePosition square in cascade.Drops.Select(drop => drop.To))
        {
            var tile = new ArcadeTileViewModel(session.Board.TileAt(square), square, step, tiles: session.Rules.Tuning.Tiles);
            _byId[tile.Id] = tile;
            Tiles.Add(tile);
        }

        SyncBoard();
        if (cascade.Drops.Count > 0)
        {
            // The tiles' quiet tumble as they fall and the new ones drop in.
            _audio.SoundEffects.Play(SoundEffect.Cascade);
        }

        CascadePlayed?.Invoke(this, new ArcadeCascadeEventArgs(cascade, [.. revealed.Keys], []));
    }

    // Every tile on the board takes its square and state from the session's board (falls, faces, modifiers).
    private bool DarkAt(ArcadeSession session, TilePosition square)
    {
        if (session.LanternLit)
        {
            return false;
        }

        if (session.ActiveWeather.Contains(WeatherKind.PowerSurge))
        {
            return true;
        }

        if (!session.ActiveWeather.Contains(WeatherKind.Eclipse))
        {
            return false;
        }

        TilePosition center = _inspected?.Position ?? new TilePosition(Rows / 2, Columns / 2);
        return center != square && !center.IsAdjacentTo(square) && !session.Board.TileAt(square).Has("firefly") &&
            !session.Board.NeighborsOf(square).Any(neighbor => session.Board.TileAt(neighbor).Has("firefly"));
    }

    private bool TryDig(ArcadeTileViewModel tile)
    {
        if (tile.Position == _lastDug)
        {
            return true;
        }

        _lastDug = null;
        if (tile.ModifierId != "buried-sand" || _session?.DigSand(tile.Position) is not { } layers)
        {
            return false;
        }

        _onlineInput?.Dig(tile.Position, _session.Board.Columns);
        _lastDug = tile.Position;
        SyncBoard();
        ShowFeedback(layers == 0 ? "Letter uncovered" : "Brush this space once more", good: true, bad: false);
        return true;
    }

    private void SyncBoard()
    {
        ArcadeSession session = _session!;
        ArcadeBoard board = session.Board;
        IReadOnlyList<int>? rod = session.LightningRod;
        foreach (TilePosition square in board.Positions)
        {
            ArcadeTile tile = board.TileAt(square);
            if (_byId.TryGetValue(tile.Id, out ArcadeTileViewModel? view))
            {
                view.Update(tile, square, board.IsSubmerged(square), DarkAt(_session!, square), _session!.Visits, board.IsCovered(square), _session.LanternLit, board.IsOccupied(square));
                view.IsGoalLit = _session.Goal?.Lit.Contains(square) == true;
                view.IsMarked = Weather.Marks(square) || session.Boss?.MarkedTile == tile.Id;
                view.IsRodTarget = rod?.Contains(tile.Id) == true;
            }
        }

        // Play goes on while the player picks: the lit tiles follow the board, and a pick it no longer allows is let go.
        if (Targeting.Consumable is { } targeted)
        {
            Targeting.Follow(Targets(session, targeted.Kind));
            LightTargets();
        }
    }

    // The board's area in the arcade overlay's coordinates (where its one-shots play), from its corner tiles.
    private FxRect? OverlayBoardArea() =>
        Geometry?.TileRect(new TilePosition(0, 0)) is { } first && Geometry.TileRect(new TilePosition(Rows - 1, Columns - 1)) is { } last
            ? new FxRect(first.X, first.Y, last.Right - first.X, last.Bottom - first.Y)
            : null;

    // A preset over the HUD's clock (Slow-mo's ripple, Clock Freeze's frost, +15 s's burst), none under reduced motion.
    private void PlayAtClock(string presetId)
    {
        if (!ReducedMotion && Geometry?.ClockRect is { } clock)
        {
            _effects.PresetPlayed(presetId, clock);
        }
    }

    // The board's bombs take their state from the session: a fuse in its last seconds burns faster.
    private void SyncFuses()
    {
        ArcadeBoard board = _session!.Board;
        foreach (TilePosition square in board.Positions)
        {
            ArcadeTile tile = board.TileAt(square);
            if (tile.Has(BombModifier.ModifierId) && _byId.TryGetValue(tile.Id, out ArcadeTileViewModel? view))
            {
                view.Update(tile, square, board.IsSubmerged(square), DarkAt(_session, square), _session.Visits, board.IsCovered(square), _session.LanternLit, board.IsOccupied(square));
                view.IsGoalLit = _session.Goal?.Lit.Contains(square) == true;
            }
        }
    }

    private void RemoveDueBursts()
    {
        for (int i = _bursting.Count - 1; i >= 0; i--)
        {
            if (_playClock >= _bursting[i].DueAt)
            {
                Tiles.Remove(_bursting[i].Tile);
                _bursting.RemoveAt(i);
            }
        }
    }

    private void ClearHints()
    {
        foreach (ArcadeTileViewModel tile in Tiles)
        {
            tile.IsHinted = false;
        }
    }

    private async Task UseSlotAsync(ArcadeSlotViewModel slot)
    {
        if (!HasLoadout || !CanPlay || slot.Consumable is not { } consumable)
        {
            return;
        }

        if (_economy.Bank.CountOf(consumable.Id) == 0)
        {
            ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"No {consumable.Name} left"), good: false, bad: true);
            RefreshSlots();
            return;
        }

        if (ConsumableTarget.IsTargeted(consumable.Kind))
        {
            BeginTargeting(consumable);
            return;
        }

        await SettleUseAsync(ConsumableEffects.Apply(_session!, consumable)).ConfigureAwait(true);
    }

    // A targeted consumable lights the tiles it can take, or is refused and kept when it has none (or a Lightning Rod
    // already waits for its storm).
    private void BeginTargeting(ConsumableDefinition consumable)
    {
        ConsumableUse check = ConsumableEffects.Apply(_session!, consumable);
        if (check.Status != ConsumableUseStatus.NeedsTargets)
        {
            _ = SettleUseAsync(check);
            return;
        }

        Targeting.Begin(consumable, Targets(_session!, consumable.Kind));
        _audio.SoundEffects.Play(SoundEffect.TargetMode);
        ClearSelection();
        IsDragging = false;
        LightTargets();
    }

    private void OnTargetsPicked(object? sender, ArcadeTargetsPickedEventArgs e)
    {
        LightTargets();
        if (_session is { } session && CanPlay)
        {
            _ = SettleUseAsync(ConsumableEffects.Apply(session, e.Consumable, e.Picks));
        }
    }

    private void OnTargetingCanceled(object? sender, EventArgs e)
    {
        _audio.SoundEffects.Play(SoundEffect.TargetCancel);
        LightTargets();
        ShowFeedback("Canceled: the consumable is kept", good: false, bad: false);
    }

    // The targeted consumable's candidates are lit, its picks marked; nothing is lit when nothing is targeted.
    private void LightTargets()
    {
        foreach (ArcadeTileViewModel tile in Tiles)
        {
            tile.IsTargetable = Targeting.IsActive && !tile.IsBursting && Targeting.CanTake(tile.Position);
            tile.IsPicked = Targeting.IsActive && !tile.IsBursting && Targeting.IsPicked(tile.Position);
        }
    }

    // A consumable's use or refusal on the screen; one used is taken from the bank and saved.
    private async Task SettleUseAsync(ConsumableUse use)
    {
        ConsumableDefinition consumable = use.Consumable;
        switch (use.Status)
        {
            case ConsumableUseStatus.Used:
                ShowUse(use);
                break;
            case ConsumableUseStatus.NothingToPick:
                ShowFeedback(NothingToPickText(consumable.Kind), good: false, bad: true);
                return;
            case ConsumableUseStatus.TargetGone:
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"The board changed: {consumable.Name} kept"), good: false, bad: true);
                return;
            case ConsumableUseStatus.NothingToHint:
                ShowFeedback("No word is left to hint", good: false, bad: true);
                return;
            case ConsumableUseStatus.ClockFull:
                ShowFeedback("The clock is already full", good: false, bad: true);
                return;
            case ConsumableUseStatus.AlreadyRunning:
                ShowFeedback(AlreadyRunningText(consumable.Kind), good: false, bad: true);
                return;
            case ConsumableUseStatus.HintStillLit:
                ShowFeedback("Trace the lit tiles first", good: false, bad: true);
                return;
            case ConsumableUseStatus.NothingToClear:
                ShowFeedback(NothingToClearText(consumable.Kind), good: false, bad: true);
                return;
            case ConsumableUseStatus.NotInPlay:
                ShowFeedback("An Extra Life is spent when a level fails", good: false, bad: true);
                return;
            default:
                return;
        }

        UpdateHud();
        try
        {
            await _economy.TakeAsync(consumable.Id).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save the use of {Consumable}", consumable.Id);
        }

        RefreshSlots();
    }

    // Why a time effect already running refuses another: a freeze is on, a slow is on, or a slow waits out a freeze; or
    // the board is anchored, a Lantern is lit or a Shield is up already, or a Lightning Rod waits for its storm.
    private string AlreadyRunningText(ConsumableKind kind)
    {
        switch (kind)
        {
            case ConsumableKind.ClockFreeze:
                return "The clock is already frozen";
            case ConsumableKind.Anchor:
                return "The board is already anchored";
            case ConsumableKind.LightningRod:
                return "A Lightning Rod already waits for the storm";
            case ConsumableKind.Lantern:
                return "The Lantern is already lit";
            case ConsumableKind.Shield:
                return "A Shield is already up";
            default:
                break;
        }

        return _session is { Timer: { IsFrozen: true, SlowRemaining.Ticks: > 0 } } ? SlowWaitingFeedback : "Slow-mo is already on";
    }

    private void ShowUse(ConsumableUse use)
    {
        ConsumableDefinition consumable = use.Consumable;
        _audio.SoundEffects.Play(UseSound(consumable.Kind));
        PresentVisits(use.Visits);
        switch (consumable.Kind)
        {
            case ConsumableKind.Lantern:
                SyncBoard();
                _audio.SoundEffects.Play(SoundEffect.CipherReveal);
                ShowFeedback("Lantern lit · hidden letters revealed", good: true, bad: false);
                break;
            case ConsumableKind.Brace:
                _audio.SoundEffects.Play(SoundEffect.AnchorHold);
                ShowFeedback("Board braced · earthquake stopped", good: true, bad: false);
                break;
            case ConsumableKind.Vacuum:
                SyncBoard();
                _audio.SoundEffects.Play(SoundEffect.WindGust);
                ShowFeedback("Vacuum cleared the sand and fog", good: true, bad: false);
                break;
            case ConsumableKind.Remote:
                SyncBoard();
                _audio.SoundEffects.Play(SoundEffect.TileFlip);
                ShowFeedback("Every Retro TV is LIVE", good: true, bad: false);
                break;
            case ConsumableKind.Shield:
                _audio.SoundEffects.Play(SoundEffect.AnchorHold);
                ShowFeedback("Shield ready · guards one breath or Meteor Shower", good: true, bad: false);
                break;
            case ConsumableKind.SlowMo:
                PlayAtClock(FxPresetIds.TimeRipple);
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Slow-mo: the clock runs at half speed for {consumable.Duration.TotalSeconds:0} s"), good: true, bad: false);
                break;
            case ConsumableKind.ClockFreeze:
                PlayAtClock(FxPresetIds.FrostCrust);
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Clock frozen for {consumable.Duration.TotalSeconds:0} s"), good: true, bad: false);
                break;
            case ConsumableKind.AddTime:
                if (Geometry?.ClockRect is { } clock)
                {
                    _effects.SpritePlayed("clock_bonus", clock);
                }

                PlayAtClock(FxPresetIds.ClockBurst);
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"+{use.TimeAdded.TotalSeconds:0} s on the clock"), good: true, bad: false);
                break;
            case ConsumableKind.Shake:
                ClearHints();
                SyncBoard();
                CascadePlayed?.Invoke(this, new ArcadeCascadeEventArgs(CascadeResult.None, [], [.. use.Shake!.Rolled.Select(square => _session!.Board.TileAt(square).Id)]));
                foreach (TilePosition square in use.Shake!.Rolled)
                {
                    PlayParticles(FxPresetIds.DiceTumble, square);
                }

                ShowFeedback("Shaken: every plain tile rolled again", good: true, bad: false);
                break;
            case ConsumableKind.MeltIce:
            case ConsumableKind.CutVines:
            case ConsumableKind.DefuseBombs:
                if (use.Cleared is not null)
                {
                    ShowClear(use);
                }

                break;
            case ConsumableKind.DrainWater:
                // The lit hint stays lit: its path was found above the water, so draining doesn't break it.
                foreach (TilePosition square in _session!.Board.Positions.Where(square => square.Row >= _session.Board.Rows - use.Drained!.RowsBefore))
                {
                    PlaySprite("water_ripple", square);
                }

                SyncBoard();
                Report(ArcadeEvents.ForConsumable(use));
                ShowFeedback("Pump: the water drained away", good: true, bad: false);
                break;
            case ConsumableKind.Anchor:
                // The chain border shows at once; the board view drops it into place along the tray.
                IsAnchorHolding = _session!.IsAnchored;
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Anchor: the board holds still for {consumable.Duration.TotalSeconds:0} s"), good: true, bad: false);
                break;
            case ConsumableKind.Wild:
                SyncBoard();
                PlaySprite(FxSpriteNames.WildcardReveal, use.Picked[0]);
                ShowFeedback("Wild: the tile takes any letter now", good: true, bad: false);
                break;
            case ConsumableKind.Swap:
                SyncBoard();
                TileMovesPlayed?.Invoke(this, new ArcadeTileMovesEventArgs(use.Moves, []));
                foreach (TilePosition square in use.Picked)
                {
                    PlayParticles(FxPresetIds.SwapSparks, square);
                }

                ShowFeedback("Swap: the two tiles traded places", good: true, bad: false);
                break;
            case ConsumableKind.Hammer:
                PlaySprite(ArcadeTileArt.HammerSmash, use.Picked[0]);
                ApplyCascade(use.Cascade!, new Dictionary<int, char>());
                ShowFeedback("Hammer: smashed", good: true, bad: false);
                break;
            case ConsumableKind.LightningRod:
                SyncBoard();
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Lightning Rod: the next storm strikes your {use.Picked.Count} tiles"), good: true, bad: false);
                break;
            case ConsumableKind.Hint:
                ArcadeHint hint = use.Hint!;
                ClearHints();
                foreach (TilePosition square in hint.Path)
                {
                    if (_byId.TryGetValue(_session!.Board.TileAt(square).Id, out ArcadeTileViewModel? tile))
                    {
                        tile.IsHinted = true;
                    }
                }

                int[] indices = [.. hint.Path.Select(IndexOf)];
                _effects.HintTrail(indices);
                _effects.HintPulse(indices[0]);
                ShowFeedback(string.Create(CultureInfo.InvariantCulture, $"Hint: trace the lit tiles ({hint.Word.Length} letters)"), good: true, bad: false);
                break;
            default:
                break;
        }
    }

    private void UpdateHud()
    {
        if (_session is not { } session)
        {
            return;
        }

        Score = session.Score;
        ArcadeTimer timer = session.Timer;
        TimeText = FormatTime(timer.Remaining);
        TimeSpan full = timer.MaximumTime ?? session.Rules.StartTime;
        TimeProgress = full > TimeSpan.Zero ? Math.Clamp(timer.Remaining / full, 0, 1) : 0;
        IsTimeLow = timer.Remaining <= LowTime && !timer.IsOut;
        IsSlowed = timer.IsSlowed;
        IsSlowWaiting = timer.IsFrozen && timer.SlowRemaining > TimeSpan.Zero;
        IsFrozen = timer.IsFrozen;
        UpdateActors(session, []);
        var active = (Sloth: session.Companion?.IsSlowing == true, Lantern: session.LanternLit, Shield: session.ShieldReady);
        if (_activeTools != active)
        {
            _activeTools = active;
            Protection = string.Join(" · ", new[] { active.Sloth ? "Sloth slows time" : null, active.Lantern ? "Lantern lit" : null, active.Shield ? "Shield ready" : null }.OfType<string>());
        }

        OnPropertyChanged(nameof(BoardNotice));
        IsAnchorHolding = session.IsAnchored;
        BoardGoal = session.Goal?.Kind switch
        {
            ArcadeBoardGoalKind.GoldenWord => "Golden Word",
            ArcadeBoardGoalKind.LightBoard => "Light the Board",
            _ => string.Empty,
        };
        GoalProgress = session.Goal switch
        {
            { Complete: true, Kind: ArcadeBoardGoalKind.GoldenWord } done => $"{done.Word} · +{ArcadeBoardGoal.GoldenBonus:N0} points",
            { Complete: true } => $"All spaces lit · +{ArcadeBoardGoal.LightBonus:N0} points",
            { Kind: ArcadeBoardGoalKind.GoldenWord, Word.Length: > 0 } golden => $"Starts with {golden.Word[0]} · {golden.Word.Length} letters",
            { Kind: ArcadeBoardGoalKind.GoldenWord } => "A clue appears when the board opens up.",
            { } light => $"{light.Lit.Count} of {light.SpaceCount} spaces lit",
            _ => string.Empty,
        };
        ComboText = string.Create(CultureInfo.InvariantCulture, $"×{session.Combo.MultiplierHundredths / 100.0:0.00}");
        ComboFill = session.Combo.Fill;
        ComboHeat = session.Combo.Heat;
        IsFever = session.Fever.IsActive;
        FeverText = IsFever
            ? string.Create(CultureInfo.InvariantCulture, $"Fever ×{session.Fever.CurrentMultiplier} · {Math.Ceiling(session.Fever.Remaining.TotalSeconds):0} s")
            : string.Empty;
        Coins = _economy.Wallet.Coins + session.CoinsEarned;
        RefreshSlots();
        OnPropertyChanged(nameof(CanFinishStage));
        FinishStageCommand.RaiseCanExecuteChanged();
    }

    private void AnnounceCountdown()
    {
        if (_session is not { } session || session.Timer.IsOut || session.Timer.Remaining > LowTime)
        {
            return;
        }

        int second = (int)Math.Ceiling(session.Timer.Remaining.TotalSeconds);
        if (second < _lastWarnedSecond)
        {
            _lastWarnedSecond = second;
            _audio.SoundEffects.Play(SoundEffect.TimerWarning);
        }
    }

    private void ShowFeedback(string text, bool good, bool bad)
    {
        FeedbackIcon = null;
        FeedbackText = text;
        IsFeedbackGood = good;
        IsFeedbackBad = bad;
    }

    // Torch or Shears cleared a modifier from every tile at once: each plays its one-shot, the board shows it, and the
    // counters move.
    private void ShowClear(ConsumableUse use)
    {
        ClearedTiles cleared = use.Cleared!;
        ConsumableKind kind = use.Consumable.Kind;
        SoundEffect clearSound = kind switch
        {
            ConsumableKind.MeltIce => SoundEffect.IceMelt,
            ConsumableKind.DefuseBombs => SoundEffect.BombDefuse,
            _ => SoundEffect.VineCut,
        };
        _audio.SoundEffects.Play(clearSound);

        // The Torch's flame wall and the Shears' snip cross the board, left to right, over the tiles they clear. A sheet
        // lands its art's anchor on its box's center: the flames' is their base, so the wall stands on the board's bottom
        // edge and rises over the tiles, never over the HUD; the shears' is their pivot, at the board's middle.
        if (ArcadeTileArt.Sweep(kind) is { } sweep && OverlayBoardArea() is { } board && Geometry?.TileRect(new TilePosition(0, 0)) is { } tile)
        {
            float box = Math.Min(board.Height * 0.6f, tile.Width * 2.4f);
            float middle = kind == ConsumableKind.MeltIce ? board.Bottom : board.Y + (board.Height / 2);
            float top = middle - (box / 2);
            _effects.SpriteSwept(sweep, new FxRect(board.X - (box / 2), top, box, box), new FxRect(board.Right - (box / 2), top, box, box));
        }

        if (ArcadeTileArt.ClearedBy(kind) is { } sheet)
        {
            foreach (TilePosition square in cleared.Squares)
            {
                PlaySprite(sheet, square);
                PlayParticles(kind == ConsumableKind.CutVines ? FxPresetIds.VineLeaves : null, square);
            }
        }

        SyncBoard();
        Report(ArcadeEvents.ForConsumable(use));
        int count = cleared.Squares.Count;
        string tiles = count == 1 ? "tile" : "tiles";
        string vines = count == 1 ? "vine" : "vines";
        string text = kind switch
        {
            ConsumableKind.MeltIce => string.Create(CultureInfo.InvariantCulture, $"Torch: {count} frozen {tiles} melted"),
            ConsumableKind.DefuseBombs => string.Create(CultureInfo.InvariantCulture, $"Defuse: {count} {(count == 1 ? "bomb" : "bombs")} disarmed"),
            _ => string.Create(CultureInfo.InvariantCulture, $"Shears: {count} {vines} cut"),
        };
        ShowFeedback(text, good: true, bad: false);
    }

    // Takes the sprite packs a level or wave draws from, giving back the last one's. Any not brought ahead decode on a
    // worker thread: a boss takes about a second, and the screen stays alive meanwhile.
    private async Task TakePacksAsync(IEnumerable<string> mechanics)
    {
        if (_sprites is null || _disposed)
        {
            return;
        }

        // The packs brought ahead are given back only once this lease holds them (PacksTaken).
        CancellationToken closing = _closing.Token;
        IReadOnlyList<string> packs = _sprites.PacksFor(SheetsOf(mechanics));
        (SpritePackLease lease, IReadOnlyList<string> problems) = await _sprites.AcquireAsync(packs, closing).ConfigureAwait(true);
        if (problems.Count > 0 && !_disposed)
        {
            // The last level's visitors and packs may have left no room: they go first, and the packs are asked for again.
            ReleaseVisitors();
            _packs?.Dispose();
            _packs = lease;
            (lease, problems) = await _sprites.AcquireAsync(packs, closing).ConfigureAwait(true);
        }

        if (_disposed)
        {
            lease.Dispose();
            return;
        }

        SpritePackLease? previous = _packs;
        _packs = lease;
        PacksTaken(previous, problems);
    }

    // Brings the next level's or wave's packs while this one plays or its result shows, so it starts with no wait. One the
    // budget refuses now is asked for again when its level starts (TakePacksAsync), which makes room for it.
    private async Task PrepareNextPacksAsync(IEnumerable<string> mechanics) => _ = await _nextPacks.TakeAsync(SheetsOf(mechanics)).ConfigureAwait(true);

    private void PacksTaken(SpritePackLease? previous, IReadOnlyList<string> problems)
    {
        previous?.Dispose();
        _nextPacks.Clear();
        if (problems.Count > 0 && _logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning("Some Arcade sprite packs were left out: {Problems}", string.Join(" ", problems));
        }
    }

    // The sheets a level's tiles, weather, bosses and the player's consumables draw from.
    private IReadOnlyList<string> SheetsOf(IEnumerable<string> mechanics)
    {
        IEnumerable<string> consumables = (HasLoadout ? ConsumableLoadout.Fill(_economy.Loadout, _economy.Bank, _economy.Economy) : [])
            .Select(id => id is not null && _economy.Economy.TryFind(id, out ConsumableDefinition? consumable) ? consumable : null)
            .SelectMany(consumable => consumable is null ? [] : ArcadeTileArt.SheetsOf(consumable.Kind));
        IEnumerable<string> bosses = mechanics.Select(BossArt.For).SelectMany(art => art?.Sheets ?? []);
        string[] revive = _economy.Economy.ExtraLife is null ? [] : [ReviveSheet];
        return [.. ArcadeTileArt.SheetsFor(mechanics), .. consumables, .. bosses, .. revive];
    }

    // Starts the clock, once every intro card the level's tiles call for has been read.
    private async Task BeginAfterIntrosAsync(IEnumerable<string> mechanics)
    {
        IReadOnlyList<IntroCard> cards = await UnseenCardsAsync(mechanics).ConfigureAwait(true);
        if (_disposed || _leaving)
        {
            return;
        }

        if (cards.Count == 0)
        {
            Begin();
            return;
        }

        Trophy = null;
        Phase = ArcadePhase.Playing;
        QueueIntros(cards, startsTheClock: true);
    }

    // An Endless wave that brings a tile the player hasn't met stops the clock for its card. The clock stops while the
    // cards seen are read, and further ticks wait. A quit, or a pause while the run goes on, wins: no card, and the
    // method says the tick shouldn't go on. A run whose clock that tick ran out shows no card and goes on to its end.
    private async Task<bool> IntroduceWaveAsync(IReadOnlyList<string> mechanics, IReadOnlyList<string>? waveArt)
    {
        if (Intro is not null)
        {
            return true;
        }

        _timer.Stop();
        _readingCards = true;
        IReadOnlyList<IntroCard> cards;
        try
        {
            if (waveArt is not null)
            {
                await TakePacksAsync(waveArt).ConfigureAwait(true);
                if (_session is { } session && !_disposed)
                {
                    _ = PrepareNextPacksAsync(WaveMechanics(session.Rules, session.Wave + 1));
                }
            }

            cards = await UnseenCardsAsync(mechanics).ConfigureAwait(true);
        }
        finally
        {
            _readingCards = false;
        }

        if (_disposed || _leaving)
        {
            return false;
        }

        if (_session is { IsOver: true })
        {
            // The tick that started the wave also ran the clock out: no card, the clock stays stopped, and the tick goes
            // on to end the run (once; a pause that came during the read gives way to the run's end).
            IsPaused = false;
            return true;
        }

        if (IsPaused || _isEnding || !IsPlaying || _session is null)
        {
            return false;
        }

        if (cards.Count == 0 || Intro is not null)
        {
            // Nothing to introduce: the clock goes on from now, the read's time unplayed.
            _lastTick = _time.GetTimestamp();
            _timer.Start();
            return true;
        }

        // A word half traced is let go, never played: the player didn't finish it.
        _arcadeSounds.Stop();
        CancelTrace();
        QueueIntros(cards, startsTheClock: false);
        return true;
    }

    // Settings opens over the paused game, and can make every intro card show again ("Show Intro Cards Again"), so the
    // cards seen are read again at the next choice: the next level, or the next Endless wave.
    private void OpenSettings()
    {
        _seenCards = null;
        _navigation.NavigateToPreservingCurrent<SettingsViewModel>();
    }

    private async Task<IReadOnlyList<IntroCard>> UnseenCardsAsync(IEnumerable<string> mechanics)
    {
        if (_introStore is null)
        {
            return [];
        }

        if (_seenCards is null)
        {
            try
            {
                _seenCards = [.. await _introStore.LoadSeenAsync().ConfigureAwait(true)];
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Without the saved list the cards show again, which costs a click, never the game.
                _logger.LogError(ex, "Couldn't read the intro cards seen");
                _seenCards = new HashSet<string>(StringComparer.Ordinal);
            }
        }

        return IntroCardCatalog.Default.Unseen(mechanics, _seenCards);
    }

    private void QueueIntros(IReadOnlyList<IntroCard> cards, bool startsTheClock)
    {
        _introQueue.Clear();
        foreach (IntroCard card in cards)
        {
            _introQueue.Enqueue(card);
        }

        _introCount = cards.Count;
        _introShown = 0;
        _introStartsTheClock = startsTheClock;
        ShowNextIntro();
    }

    private void ShowNextIntro()
    {
        if (_introQueue.TryDequeue(out IntroCard? card))
        {
            _audio.SoundEffects.Play(SoundEffect.IntroCardOpen);
            Intro = new IntroCardViewModel(card, ++_introShown, _introCount, () => CloseIntro(card));
            return;
        }

        Intro = null;
        if (_disposed || _session is not { IsOver: false })
        {
            return;
        }

        if (_introStartsTheClock)
        {
            Begin();
        }
        else if (!IsPaused)
        {
            _lastTick = _time.GetTimestamp();
            _timer.Start();
        }
    }

    private void CloseIntro(IntroCard card)
    {
        if (Intro?.Card != card)
        {
            return;
        }

        _seenCards?.Add(card.Id);
        _audio.SoundEffects.Play(SoundEffect.IntroCardClose);
        _ = SaveSeenAsync(card.Id);
        ShowNextIntro();
    }

    private async Task SaveSeenAsync(string cardId)
    {
        if (_introStore is null)
        {
            return;
        }

        try
        {
            await _introStore.MarkSeenAsync(cardId, _time.GetUtcNow().UtcDateTime).ConfigureAwait(true);
            IReadOnlySet<string> found = await _introStore.LoadDiscoveriesAsync().ConfigureAwait(true);
            int pages = IntroCardCatalog.Default.Cards.Count(card => found.Contains(card.Id));
            if (cardId.StartsWith("spell-", StringComparison.Ordinal))
            {
                int spells = found.Count(id => id.StartsWith("spell-", StringComparison.Ordinal));
                await ReportSafelyAsync([new ArcadeCounterEvent("spells.discovered", Core.Achievements.CounterKind.Best, spells)]).ConfigureAwait(true);
            }

            await ReportSafelyAsync([new ArcadeCounterEvent("tileopedia.percent-discovered", Core.Achievements.CounterKind.Best, pages * 100 / IntroCardCatalog.Default.Cards.Count)]).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't remember the intro card {Card}", cardId);
        }
    }

    // Escape goes to the topmost layer first: an intro card closes; only then does the pause menu open, or close.
    private void OnEscape() => _ = HandleEscape();

    private void OnPause() => Pause(playSound: true);

    // A level that is ending (its result being recorded) can't be paused: the pause would sit over its result, and
    // quitting from it would record the run a second time. A trace in hand is canceled, never judged: the player
    // didn't release it.
    private void Pause(bool playSound)
    {
        if (!IsPlaying || IsPaused || _isEnding)
        {
            return;
        }

        IsPaused = true;
        IsDragging = false;
        ClearSelection();
        Targeting.Cancel();
        _arcadeSounds.Stop();
        _timer.Stop();
        _effects.ClearEffects();
        if (playSound)
        {
            _audio.SoundEffects.Play(SoundEffect.Pause);
        }

        RefreshSlots();
    }

    private void OnResume()
    {
        if (!IsPaused)
        {
            return;
        }

        IsPaused = false;
        _lastTick = _time.GetTimestamp();
        if (_heldTick is { } held && _session is not null)
        {
            // The tick a pause cut short as a wave's cards were read shows now, before the weather's particles start
            // again: a weather it ended or changed is never started (and left to play out) on its way out.
            _heldTick = null;
            ShowTick(held);
        }

        Weather.Resume(WeatherArea());

        _audio.SoundEffects.Play(SoundEffect.Resume);
        RefreshSlots();
        if (IsPlaying)
        {
            _timer.Start();
        }
    }

    private async Task FinishScoredStageAsync()
    {
        if (CanFinishStage && _session is { } session)
        {
            _onlineInput?.Bank();
            session.End();
            await EndSessionAsync().ConfigureAwait(true);
        }
    }

    private Task EndSessionAsync()
    {
        if (_endSave.IsCompleted)
        {
            _endSave = EndAndSaveSessionAsync();
        }

        return _endSave;
    }

    private async Task EndAndSaveSessionAsync()
    {
        if (_isEnding || _session is not { } session)
        {
            return;
        }

        _isEnding = true;
        PauseCommand.RaiseCanExecuteChanged();
        _arcadeSounds.Stop();
        _timer.Stop();
        Targeting.Stop();
        LightTargets();
        Weather.Clear();
        IsDragging = false;
        ClearSelection();
        RefreshSlots();
        try
        {
            await ReportSafelyAsync([.. session.Visits?.CollectSlothTime() ?? [], .. session.Companion?.CollectSlothTime() ?? []]).ConfigureAwait(true);
            await SaveBoardActivityAsync(session).ConfigureAwait(true);
            if (_run is { } run)
            {
                await FinishLevelAsync(run, session).ConfigureAwait(true);
            }
            else
            {
                await FinishEndlessAsync(session).ConfigureAwait(true);
            }

            if (_online is not null && _request.OnlineTicket is { } ticket && _onlineInput is not null && (_run is null || _run.IsOver))
            {
                // The run is saved here: its receipt arrives on the result in its own time.
                _ = ShowOnlineReceiptAsync(_online.FinishArcadeAsync(ticket, _onlineInput));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save the end of an Arcade level or run");
            if (Phase == ArcadePhase.Playing)
            {
                Phase = _run is { IsOver: false } ? ArcadePhase.LevelComplete : ArcadePhase.LevelFailed;
            }
        }
        finally
        {
            _isEnding = false;
            PauseCommand.RaiseCanExecuteChanged();
            if (!_disposed)
            {
                PlayEnding();
            }
        }
    }

    private async Task ShowOnlineReceiptAsync(Task<string> receipt)
    {
        OnlineResult = "Checking the online score…";
        OnlineResult = await receipt.ConfigureAwait(true);
    }

    // Each ending has its own sound: a cleared level its fanfare, a failed one the kind "not quite", an
    // Endless run the round-end tone. A world cleared and a new Endless best are the music director's stingers.
    private void PlayEnding()
    {
        SoundEffect? ending = Phase switch
        {
            ArcadePhase.LevelComplete => SoundEffect.BoardCleared,
            ArcadePhase.LevelFailed => SoundEffect.LevelFailed,
            ArcadePhase.EndlessOver when Trophy is null => SoundEffect.RoundEnd,
            _ => null,
        };
        if (ending is { } sound)
        {
            _audio.SoundEffects.Play(sound);
        }
    }

    private async Task FinishLevelAsync(ArcadeRun run, ArcadeSession session)
    {
        await _visitorSaves.ConfigureAwait(true);
        int levelNumber = run.LevelNumber;
        ArcadeLevelResult result = run.CompleteLevel(session);
        if (_request.Challenge is null && !result.Cleared && run.CanContinue && _economy.Economy.ExtraLife is { } life && _economy.Bank.CountOf(life.Id) > 0)
        {
            // The failure waits on the player's answer: nothing is recorded until the Continue is declined.
            _offeredFailure = result;
            ResultStars = 0;
            ResultTitle = string.Create(CultureInfo.InvariantCulture, $"Level {levelNumber} Failed");
            ResultScoreText = string.Create(CultureInfo.InvariantCulture, $"Score {result.Score:N0}");
            ResultDetailText = string.Create(CultureInfo.InvariantCulture, $"Continue with an Extra Life: +{life.Duration.TotalSeconds:0} s on the same board");
            ResultCoinsText = string.Empty;
            ResultBestText = string.Create(CultureInfo.InvariantCulture, $"Extra Lives: {_economy.Bank.CountOf(life.Id)}");
            IsContinueOffered = true;
            Phase = ArcadePhase.LevelFailed;
            return;
        }

        await RecordLevelEndAsync(run, result, levelNumber).ConfigureAwait(true);
    }

    // Records a finished level (its progress, coins, a boss's first-defeat loot, the run when it is over) and opens its
    // result: the next level, the failed card, or the world cleared, a boss beaten as its own trophy moment.
    private async Task RecordLevelEndAsync(ArcadeRun run, ArcadeLevelResult result, int levelNumber)
    {
        if (_request.Challenge is { } challenge)
        {
            await FinishChallengeStageAsync(run, result, challenge).ConfigureAwait(true);
            return;
        }

        ArcadeLevelSaved saved = await _progress.RecordLevelAsync(result).ConfigureAwait(true);
        if (result.BossDefeated && saved.Record.Clears == 1)
        {
            result = result with { FirstBossDefeat = true };
        }

        await ReportAsync(saved.Events).ConfigureAwait(true);
        await _chargeSaves.ConfigureAwait(true);
        int coins = await _economy.AwardLevelAsync(result).ConfigureAwait(true);
        Coins = _economy.Wallet.Coins;
        await ReportSafelyAsync(ArcadeEvents.ForCoinsEarned(coins)).ConfigureAwait(true);

        ResultStars = result.Stars;
        ResultScoreText = string.Create(CultureInfo.InvariantCulture, $"Score {result.Score:N0}");
        string longest = result.LongestWord.Length > 0 ? result.LongestWord : "—";
        ResultDetailText = result.Cleared
            ? string.Create(CultureInfo.InvariantCulture, $"{result.WordsFound} words · longest {longest}")
            : string.Create(CultureInfo.InvariantCulture, $"The target was {run.World.Levels[levelNumber - 1].Target:N0}");
        ResultCoinsText = CoinsEarned(coins);
        ResultBestText = string.Create(CultureInfo.InvariantCulture, $"Best: {saved.Record.BestScore:N0} · {saved.Record.BestStars} of 3 stars");

        if (run.IsOver)
        {
            await RecordRunAsync(run.ToRecord(_runStartedUtc, _time.GetUtcNow().UtcDateTime)).ConfigureAwait(true);
            if (run.Outcome == ArcadeRunOutcome.WorldCleared)
            {
                ResultTitle = string.Create(CultureInfo.InvariantCulture, $"{run.World.Name} Cleared!");
                ResultScoreText = string.Create(CultureInfo.InvariantCulture, $"Run Score {run.TotalScore:N0}");
                ResultDetailText = string.Create(CultureInfo.InvariantCulture, $"All {run.World.Levels.Count} levels · last level {result.Score:N0}");
                TrophyScoreText = run.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                Trophy = run.World.Levels[^1].Boss is { } boss ? TrophyMoment.BossDefeated(boss.Name) : TrophyMoment.WorldCleared(run.World.Name);
                if (saved.Progress.CampaignComplete && saved.Record.Clears == 1)
                {
                    ResultTitle = "Campaign Complete!";
                    ResultDetailText = $"All {saved.Progress.Levels} levels cleared · {saved.Progress.TotalStars} stars";
                    Trophy = new TrophyMoment(TrophyMomentKind.WorldCleared, "Twelve Worlds Cleared!");
                }

                Phase = ArcadePhase.WorldCleared;
            }
            else
            {
                ResultTitle = string.Create(CultureInfo.InvariantCulture, $"Level {levelNumber} Failed");
                Phase = ArcadePhase.LevelFailed;
            }

            return;
        }

        ResultTitle = string.Create(CultureInfo.InvariantCulture, $"Level {levelNumber} Cleared!");
        Phase = ArcadePhase.LevelComplete;
        _ = PrepareNextPacksAsync(MechanicsOf(run.Level));
    }

    private async Task FinishEndlessAsync(ArcadeSession session)
    {
        ArcadeRunRecord record = ArcadeRunRecord.ForEndless(session, _runStartedUtc, _time.GetUtcNow().UtcDateTime);
        int previousBest = (await _progress.GetBestsAsync().ConfigureAwait(true)).EndlessBestScore;
        await RecordRunAsync(record).ConfigureAwait(true);
        await _chargeSaves.ConfigureAwait(true);
        int coins = await _economy.AwardEndlessAsync(session.Score, session.CoinsEarned).ConfigureAwait(true);
        Coins = _economy.Wallet.Coins;
        await ReportSafelyAsync(ArcadeEvents.ForCoinsEarned(coins)).ConfigureAwait(true);
        ArcadeBests bests = await _progress.GetBestsAsync().ConfigureAwait(true);
        ResultTitle = "Time's Up!";
        ResultStars = 0;
        ResultScoreText = string.Create(CultureInfo.InvariantCulture, $"Score {session.Score:N0}");
        ResultDetailText = string.Create(CultureInfo.InvariantCulture, $"Survived {FormatTime(session.Timer.Elapsed)} · wave {session.Wave} · {session.Words.Count} words");
        ResultCoinsText = CoinsEarned(coins);
        ResultBestText = string.Create(CultureInfo.InvariantCulture, $"Best: {bests.EndlessBestScore:N0} · longest {FormatTime(bests.EndlessLongestSurvival)}");
        TrophyScoreText = session.Score.ToString("N0", CultureInfo.InvariantCulture);
        Trophy = TrophyMoment.ForEndless(session.Score, previousBest);
        Phase = ArcadePhase.EndlessOver;
    }

    private async Task FinishChallengeStageAsync(ArcadeRun run, ArcadeLevelResult result, ArcadeChallenge challenge)
    {
        await _chargeSaves.ConfigureAwait(true);
        ResultStars = result.Stars;
        ResultCoinsText = string.Empty;
        ResultBestText = string.Empty;
        ResultScoreText = $"{run.TotalScore:N0} points";
        ResultDetailText = $"{run.LevelsCleared} of {challenge.Scenes.Count} stages cleared";
        if (!run.IsOver)
        {
            ResultTitle = "Stage Cleared!";
            Phase = ArcadePhase.LevelComplete;
            _ = PrepareNextPacksAsync(MechanicsOf(run.Level));
            return;
        }

        await RecordRunAsync(run.ToRecord(_runStartedUtc, _time.GetUtcNow().UtcDateTime)).ConfigureAwait(true);
        ResultTitle = result.Cleared ? challenge.World.Name + " Cleared!" : challenge.World.Name + " Over";
        if (challenge.Mode == ArcadeMode.WeeklyGauntlet)
        {
            var scores = await _progress.GetWeeklyScoresAsync(challenge.World.Id).ConfigureAwait(true);
            ResultBestText = scores.Count > 0 ? $"Weekly best · {scores[0].Score:N0}" : string.Empty;
        }

        string course = challenge.Mode == ArcadeMode.WeeklyGauntlet ? " · week of " + challenge.World.Id[7..] : string.Empty;
        _shareText = $"{challenge.World.Name}{course} · {run.TotalScore:N0} points · {ResultDetailText}";
        OnPropertyChanged(nameof(CanShareChallenge));
        Trophy = null;
        Phase = result.Cleared ? ArcadePhase.WorldCleared : ArcadePhase.LevelFailed;
    }

    private async Task ShareChallengeAsync()
    {
        if (_shareText is not null && _clipboard is not null)
        {
            ResultBestText = await _clipboard.SetTextAsync(_shareText).ConfigureAwait(true) ? "Result copied." : "Couldn’t copy the result.";
        }
    }

    private async Task RecordRunAsync(ArcadeRunRecord record)
    {
        if (_request.Challenge is { } challenge)
        {
            record = record with { Mode = challenge.Mode, WorldId = challenge.World.Id };
        }

        IReadOnlyList<ArcadeCounterEvent> events = await _progress.RecordRunAsync(record).ConfigureAwait(true);
        await ReportAsync(events).ConfigureAwait(true);
    }

    // Passes events as play goes (a word's, a tick's, a consumable's) without holding the board up.
    private void Report(IReadOnlyList<ArcadeCounterEvent> events)
    {
        if (events.Count > 0)
        {
            _iceThawed += (int)events.Where(e => e.CounterId == ArcadeEvents.IceLayersThawed).Sum(e => e.Value);
            _ = ReportSafelyAsync(events);
        }
    }

    private async Task ReportSafelyAsync(IReadOnlyList<ArcadeCounterEvent> events)
    {
        try
        {
            await ReportAsync(events).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't record Arcade achievement progress");
        }
    }

    private async Task ReportAsync(IEnumerable<ArcadeCounterEvent> events)
    {
        IReadOnlyList<Achievement> unlocked = ArcadeEvents.Report(_achievements, events);
        foreach (Achievement achievement in unlocked)
        {
            await _achievementRepository.SaveAsync(achievement).ConfigureAwait(true);
        }

        if (unlocked.Count > 0)
        {
            _audio.SoundEffects.Play(SoundEffect.AchievementUnlock);
            foreach (Achievement achievement in unlocked)
            {
                _toasts.Show(achievement);
            }
        }
    }

    private void ContinueAfterLevel()
    {
        if (_run is not { IsOver: false } run || Phase != ArcadePhase.LevelComplete)
        {
            return;
        }

        if (_request.Challenge is not null)
        {
            _ = StartSafelyAsync(StartLevelAsync);
            return;
        }

        ShopOffers.Clear();
        foreach (ShopOffer offer in ArcadeShop.StockFor(run.Seed, run.LevelNumber, _economy.Economy, [.. run.World.Levels.Skip(run.LevelNumber - 1)]))
        {
            ShopOffers.Add(new ArcadeShopOfferViewModel(offer, item => _ = BuyAsync(item)));
        }

        if (ArcadeShop.ExtraLifeOffer(_economy.Economy) is { } extraLife)
        {
            ShopOffers.Add(new ArcadeShopOfferViewModel(extraLife, item => _ = BuyAsync(item)));
        }

        ShopMessage = string.Create(CultureInfo.InvariantCulture, $"Stock up for level {run.LevelNumber}.");
        RefreshShop();
        Phase = ArcadePhase.Shop;
    }

    private async Task BuyAsync(ArcadeShopOfferViewModel offer)
    {
        if (Phase != ArcadePhase.Shop)
        {
            return;
        }

        try
        {
            bool bankWasFull = ArcadeEvents.IsBankFull(_economy.Economy, _economy.Bank);
            PurchaseResult result = await _economy.BuyAsync(offer.Offer).ConfigureAwait(true);
            ShopMessage = result.Message;
            if (result.IsBought)
            {
                await ReportSafelyAsync(ArcadeEvents.ForBank(result.Offer.Price, bankWasFull, ArcadeEvents.IsBankFull(_economy.Economy, _economy.Bank))).ConfigureAwait(true);
            }

            _audio.SoundEffects.Play(result.IsBought ? SoundEffect.Purchase : SoundEffect.WordInvalid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save a purchase of {Consumable}", offer.Offer.Consumable.Id);
            ShopMessage = "The purchase couldn't be saved. Try again.";
        }

        Coins = _economy.Wallet.Coins;
        RefreshShop();
    }

    private void RefreshShop()
    {
        foreach (ArcadeShopOfferViewModel offer in ShopOffers)
        {
            offer.Refresh(_economy.Wallet, _economy.Bank);
        }
    }

    // The boss stage for a boss level's session (its art, its impacts), or none, collapsing the region.
    private void ShowBoss(ArcadeSession? session)
    {
        if (_boss is { } old)
        {
            old.Impact -= OnBossImpact;
        }

        _boss = session?.Boss is { } fight && BossArt.For(fight.Boss.Id) is { } art ? new BossStageViewModel(fight, art) : null;
        if (_boss is { } stage)
        {
            stage.Impact += OnBossImpact;
            _arcadeSounds.BossArrival(stage.BossId);
        }

        BossStage = _boss;
    }

    // An attack's impact frame: the hit-stop and the shake (none under reduced motion), over the board.
    private void OnBossImpact(object? sender, EventArgs e)
    {
        if (!ReducedMotion && WeatherArea() is { } board)
        {
            _effects.PresetPlayed(FxPresetIds.BossImpact, board);
        }

        // The attack's effect on each tile it changed (the Mole King's dirt burst on a stolen letter, the frost on the
        // frozen column, the flames, the strikes, the gust).
        if (_boss is { } stage)
        {
            _arcadeSounds.BossImpact(stage.BossId, stage.Strikes, _session?.IsAnchored == true);
            foreach (TilePosition square in stage.StruckSquares)
            {
                PlaySprite(stage.Art.Effect, square);
            }
        }
    }

    // The Continue: the Extra Life is spent, the revive plays over the clock, 30 s go back on it and play
    // resumes on the same board with the score (and a boss's HP and phase) kept.
    private async Task UseExtraLifeAsync()
    {
        if (!CanLeaveResult || !IsContinueOffered || _run is not { } run || _session is not { } session || _economy.Economy.ExtraLife is not { } life)
        {
            return;
        }

        _isContinuing = true;
        RaiseResultCommandStates();
        try
        {
            if (!await SpendExtraLifeAsync(life.Id).ConfigureAwait(true))
            {
                await DeclineContinueAsync().ConfigureAwait(true);
                return;
            }

            _offeredFailure = null;
            if (_disposed)
            {
                return;
            }

            IsContinueOffered = false;
            run.Continue(session, life.Duration);
            Phase = ArcadePhase.Playing;
            PlayRevive();
            UpdateHud();
            _boss?.Update();
            if (_pauseAfterContinue)
            {
                Pause(playSound: false);
            }
            else
            {
                _lastTick = _time.GetTimestamp();
                _timer.Start();
                RefreshSlots();
            }
        }
        finally
        {
            _isContinuing = false;
            _pauseAfterContinue = false;
            RaiseResultCommandStates();
        }
    }

    private async Task<bool> SpendExtraLifeAsync(string id)
    {
        int lives = _economy.Bank.CountOf(id);
        try
        {
            return await _economy.TakeAsync(id).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // TakeAsync keeps the spend in memory on a write failure. Apply the Continue to match the bank.
            _logger.LogError(ex, "Couldn't save the use of an Extra Life");
            return _economy.Bank.CountOf(id) < lives;
        }
    }

    // The revive's sheet over the clock, as the time goes back on it.
    private void PlayRevive()
    {
        _audio.SoundEffects.Play(SoundEffect.Revive);
        if (Geometry?.ClockRect is { } clock)
        {
            _effects.SpritePlayed(ReviveSheet, clock);
        }
    }

    // A Continue on offer that the player turns down (Retry, Back): the failure is recorded as it would have been.
    private async Task DeclineContinueAsync()
    {
        IsContinueOffered = false;
        if (_offeredFailure is not { } failure || _run is not { } run)
        {
            return;
        }

        _offeredFailure = null;
        await RecordLevelEndAsync(run, failure, failure.Level).ConfigureAwait(true);
    }

    private async Task RetryAsync()
    {
        if (!CanLeaveResult)
        {
            return;
        }

        if (_request.OnlineTicket is { } ticket)
        {
            _leaving = true;
            await _endSave.ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            _navigation.NavigateTo<OnlineLobbyViewModel>();
            if (_navigation.CurrentViewModel is OnlineLobbyViewModel lobby)
            {
                lobby.ReturnToCompetition(ticket.Kind);
            }

            return;
        }

        await DeclineContinueAsync().ConfigureAwait(true);

        _spellElements.Clear();
        BoardSeed seed = Mode == ArcadeMode.WeeklyGauntlet ? _request.Seed : BoardSeed.CreateRandom();
        if (Mode == ArcadeMode.Endless)
        {
            await StartEndlessAsync(seed).ConfigureAwait(true);
            return;
        }

        if (_world is not { } world)
        {
            return;
        }

        _run = ArcadeRun.Start(world, seed, _progress.Catalog.Tuning);
        _runStartedUtc = _time.GetUtcNow().UtcDateTime;
        _runExplosions = 0;
        await StartLevelAsync().ConfigureAwait(true);
    }

    // Quit from pause, or Back from a result or the shop: a run still open (a level in play, a cleared level's result,
    // the shop) ends as quit and is recorded; one already over was recorded as it ended.
    private async Task QuitAsync()
    {
        if (!CanLeaveResult)
        {
            return;
        }

        _leaving = true;
        IsPaused = false;
        _arcadeSounds.Stop();
        _timer.Stop();

        try
        {
            // A Gem's charge still being saved is written before the run is left, so the hub's reload reads it back.
            await _chargeSaves.ConfigureAwait(true);
            await _visitorSaves.ConfigureAwait(true);
            await DeclineContinueAsync().ConfigureAwait(true);
            if (QuitRun() is { } quit)
            {
                await RecordRunAsync(quit).ConfigureAwait(true);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save a quit Arcade run");
        }

        _navigation.NavigateTo<ArcadeHubViewModel>();
    }

    // Quits the run in play (a level, its result or the shop between levels) and gives its record; null when no run is
    // in play to quit.
    private ArcadeRunRecord? QuitRun()
    {
        if (Phase is not (ArcadePhase.Playing or ArcadePhase.LevelComplete or ArcadePhase.Shop))
        {
            return null;
        }

        if (_run is { IsOver: false } run)
        {
            run.Quit();
            return run.ToRecord(_runStartedUtc, _time.GetUtcNow().UtcDateTime);
        }

        if (_run is null && _session is { } session)
        {
            session.End();
            return ArcadeRunRecord.ForEndless(session, _runStartedUtc, _time.GetUtcNow().UtcDateTime);
        }

        return null;
    }

    // Records a run quit by closing the screen; a Gem's charge still being saved is written first, as Quit does.
    private async Task RecordQuitAsync(ArcadeRunRecord quit)
    {
        try
        {
            await _chargeSaves.ConfigureAwait(true);
            await RecordRunAsync(quit).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save an Arcade run left by closing its screen");
        }
    }

    private void RaiseCommandStates()
    {
        PauseCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
        SettingsCommand.RaiseCanExecuteChanged();
        ContinueCommand.RaiseCanExecuteChanged();
        ShopLoadoutCommand.RaiseCanExecuteChanged();
        NextLevelCommand.RaiseCanExecuteChanged();
        RaiseResultCommandStates();
        RefreshSlots();
    }

    private void RaiseResultCommandStates()
    {
        RetryCommand.RaiseCanExecuteChanged();
        UseExtraLifeCommand.RaiseCanExecuteChanged();
        BackToArcadeCommand.RaiseCanExecuteChanged();
    }
}
