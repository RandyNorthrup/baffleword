// <copyright file="ArcadeHubViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Microsoft.Extensions.Logging;

/// <summary>
/// The Arcade hub, opened from the Play hub's Arcade card: the ten worlds in order (each reached or locked with the
/// stars it needs, and its stars out of the most it gives), the playable worlds' Play buttons, Endless with its bests,
/// and the coins and the bank.
/// </summary>
public sealed class ArcadeHubViewModel : ViewModelBase, IEscapeHandler, IDisposable
{
    /// <summary>The hub's title.</summary>
    public const string HubTitle = "Arcade";

    /// <summary>The line under the title.</summary>
    public const string HubSubtitle = "Trace words on a living board: used tiles burst, the rest fall, new letters drop in. Clear levels for stars, or see how long you last in Endless.";

    private readonly IArcadeProgressService _progress;
    private readonly IArcadeEconomyService _economy;
    private readonly ArcadeLaunch _launch;
    private readonly TimeProvider _time;
    private readonly INavigationService _navigation;
    private readonly ILogger<ArcadeHubViewModel> _logger;
    private readonly ILookService? _looks;
    private readonly IOnboarding? _onboarding;
    private bool _disposed;
    private bool _showPrimer;
    private bool _openingRun;
    private bool _enteringRun;
    private ArcadeLaunchRequest? _pendingRun;
    private int _totalStars;
    private int _coins;
    private ArcadeBests _bests = ArcadeBests.None;
    private bool _isLoading = true;
    private WorldProgress? _standing;
    private string? _furthestWorldId;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeHubViewModel"/> class and loads the player's progress.
    /// </summary>
    /// <param name="progress">The Arcade's progress and catalog.</param>
    /// <param name="economy">The coins and the bank.</param>
    /// <param name="launch">Where the run to play is handed to the game screen.</param>
    /// <param name="navigation">Navigation.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="looks">The looks, for the worlds' thumbnails; without it the cards have no pictures.</param>
    /// <param name="onboarding">The Arcade primer, shown once before the first run.</param>
    /// <param name="clock">Clock for the weekly challenge.</param>
    public ArcadeHubViewModel(
        IArcadeProgressService progress,
        IArcadeEconomyService economy,
        ArcadeLaunch launch,
        INavigationService navigation,
        ILogger<ArcadeHubViewModel> logger,
        ILookService? looks = null,
        IOnboarding? onboarding = null,
        TimeProvider? clock = null)
    {
        _time = clock ?? TimeProvider.System;
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        _launch = launch ?? throw new ArgumentNullException(nameof(launch));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _looks = looks;
        _onboarding = onboarding;
        ContinueFromPrimerCommand = new RelayCommand(() => _ = ContinueFromPrimerAsync());
        PlayEndlessCommand = new RelayCommand(PlayEndless, () => !IsLoading);
        WeeklyCommand = new RelayCommand(PlayWeekly, () => _progress.Catalog.Worlds.Any(world => world.Levels.Count >= 10));
        RushCommand = new RelayCommand(PlayRush, () => CanRush);
        JournalCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<TileopediaViewModel>());
        LoadoutCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<LoadoutViewModel>());
        StylesCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<BoardStylesViewModel>());
        ProgressCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<PlayerJournalViewModel>());
        BackCommand = new RelayCommand(() => _navigation.NavigateTo<PlayViewModel>());
        Initialization = LoadAsync();
    }

    /// <summary>
    /// Gets the Arcade primer's points: the slots and the 1 to 3 keys, the consumables, coins and the shop.
    /// </summary>
    public static IReadOnlyList<string> PrimerPoints { get; } =
    [
        "Trace words across touching letters. Used tiles burst and new letters drop in.",
        "Reach the score target on the left before time runs out. Choose Finish Level to bank your stars, or keep playing for more.",
        "Between stages, spend coins in the shop. Use Loadout to assign up to three tools.",
        "Your equipped tools appear on the right. Click a tool or use the keys 1, 2 and 3.",
    ];

    /// <summary>Gets a value indicating whether the chosen board is replacing the hub.</summary>
    public bool IsEnteringRun { get => _enteringRun; private set => SetProperty(ref _enteringRun, value); }

    /// <summary>Gets the instructions for the first mode the player chose.</summary>
    public IReadOnlyList<string> OpeningPoints { get; private set; } = PrimerPoints;

    /// <summary>Gets the task that loads the player's progress, coins and bests.</summary>
    public Task Initialization { get; }

    /// <summary>Gets the worlds, in order.</summary>
    public ObservableCollection<ArcadeWorldCardViewModel> Worlds { get; } = [];

    /// <summary>Gets the consumables the bank holds, in catalog order.</summary>
    public ObservableCollection<ArcadeBankItemViewModel> Bank { get; } = [];

    /// <summary>Gets a value indicating whether the progress is still loading.</summary>
    public bool IsLoading
    {
        get
        {
            return _isLoading;
        }

        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                PlayEndlessCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets the player's stars across every world.</summary>
    public int TotalStars
    {
        get
        {
            return _totalStars;
        }

        private set
        {
            if (SetProperty(ref _totalStars, value))
            {
                OnPropertyChanged(nameof(TotalStarsText));
            }
        }
    }

    /// <summary>Gets the stars line, such as "14 stars".</summary>
    public string TotalStarsText => string.Create(CultureInfo.InvariantCulture, $"{TotalStars} {(TotalStars == 1 ? "star" : "stars")}");

    /// <summary>Gets the number of stages cleared across the campaign.</summary>
    public string CampaignProgress { get; private set; } = string.Empty;

    /// <summary>Gets the coins held.</summary>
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

    /// <summary>Gets a compact view of the first four bank stacks.</summary>
    public IEnumerable<ArcadeBankItemViewModel> BankPreview => Bank.Take(4);

    /// <summary>Gets the rest of the bank summarized for the hub.</summary>
    public string BankRemainder => Bank.Count > 4 ? $"+{Bank.Count - 4} more" : string.Empty;

    /// <summary>Gets a value indicating whether the bank holds nothing.</summary>
    public bool IsBankEmpty => Bank.Count == 0;

    /// <summary>Gets Endless's best score line.</summary>
    public string EndlessBestText => _bests.EndlessRuns == 0
        ? "No run yet"
        : string.Create(CultureInfo.InvariantCulture, $"Best score {_bests.EndlessBestScore:N0}");

    /// <summary>Gets Endless's longest survival line.</summary>
    public string EndlessLongestText
    {
        get
        {
            if (_bests.EndlessRuns == 0)
            {
                return "Words add time; every wave the clock runs faster.";
            }

            TimeSpan longest = _bests.EndlessLongestSurvival;
            string runs = _bests.EndlessRuns == 1 ? "run" : "runs";
            return string.Create(CultureInfo.InvariantCulture, $"Longest run {(int)longest.TotalMinutes}:{longest.Seconds:00} · {_bests.EndlessRuns} {runs}");
        }
    }

    /// <summary>Gets the command that starts an Endless run.</summary>
    public RelayCommand PlayEndlessCommand { get; }

    /// <summary>
    /// Gets a value indicating whether the Arcade primer shows: once, before the player's first run.
    /// </summary>
    public bool ShowPrimer
    {
        get => _showPrimer;
        private set => SetProperty(ref _showPrimer, value);
    }

    /// <summary>
    /// Gets the command that closes the primer, remembering it, and starts the run it held back.
    /// </summary>
    public RelayCommand ContinueFromPrimerCommand { get; }

    /// <summary>Gets the command that goes back to the Play hub.</summary>
    public RelayCommand BackCommand { get; }

    /// <summary>Gets the command for the week's seeded challenge.</summary>
    public RelayCommand WeeklyCommand { get; }

    /// <summary>Gets the command for a boss rematch sequence.</summary>
    public RelayCommand RushCommand { get; }

    /// <summary>Gets a value indicating whether a world has been cleared for Boss Rush.</summary>
    public bool CanRush => _standing?.Worlds.Any(w => w.World.IsPlayable && w.LevelsCleared == w.World.Levels.Count && w.World.Levels[^1].Boss is not null) == true;

    /// <summary>Gets the local weekly standings.</summary>
    public string WeeklyScores { get; private set; } = string.Empty;

    /// <summary>Gets the command to browse campaign entries.</summary>
    public RelayCommand JournalCommand { get; }

    /// <summary>Gets the action to choose the three consumable slots.</summary>
    public RelayCommand LoadoutCommand { get; }

    /// <summary>Gets the action for previewing and equipping earned board styles.</summary>
    public RelayCommand StylesCommand { get; }

    /// <summary>Gets the action for the player's experience and daily quests.</summary>
    public RelayCommand ProgressCommand { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <summary>Refreshes the wallet read by a returning quest screen.</summary>
    public void RefreshWallet() => ShowEconomy();

    /// <inheritdoc/>
    public void Dispose()
    {
        // Set first: a load still awaiting its reads sees it and builds nothing after (no card, no thumbnail).
        _disposed = true;
        ClearWorlds();
    }

    private async Task LoadAsync()
    {
        try
        {
            // Back and Escape stay enabled while the hub loads, so it may be left (and disposed) during any read: after
            // each, a disposed hub stops before it builds or announces anything.
            WorldProgress progress = await _progress.GetWorldProgressAsync().ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            ShowWorlds(progress);
            _bests = await _progress.GetBestsAsync().ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            OnPropertyChanged(nameof(EndlessBestText));
            OnPropertyChanged(nameof(EndlessLongestText));
            await _economy.LoadAsync().ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            ShowEconomy();
            await RefreshWeeklyAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't load the Arcade progress");
        }
        finally
        {
            if (!_disposed)
            {
                IsLoading = false;
            }
        }
    }

    private void ShowWorlds(WorldProgress progress)
    {
        _standing = progress;
        OnPropertyChanged(nameof(CanRush));
        RushCommand.RaiseCanExecuteChanged();
        ClearWorlds();
        foreach (WorldStanding standing in progress.Worlds)
        {
            Worlds.Add(new ArcadeWorldCardViewModel(standing, progress.TotalStars, Play, ThumbnailFor(standing)));
        }

        TotalStars = progress.TotalStars;
        CampaignProgress = progress.CampaignComplete ? "Campaign Complete!" : $"{progress.LevelsCleared} of {progress.Levels} levels";
        OnPropertyChanged(nameof(CampaignProgress));
        _furthestWorldId = progress.Worlds.LastOrDefault(standing => standing.IsReached)?.World.Id;
    }

    // A world's picture is its look's thumbnail, muted while the world is locked.
    private IImage? ThumbnailFor(WorldStanding standing)
    {
        if (_looks?.Catalog is not { } catalog || !catalog.TryGet(standing.World.LookId, out LookDefinition? look))
        {
            return null;
        }

        IImage? picture = _looks.LoadThumbnail(look);
        if (standing.IsReached || picture is not Bitmap bitmap)
        {
            return picture;
        }

        using (bitmap)
        {
            return ImageTone.Mute(bitmap);
        }
    }

    private void ClearWorlds()
    {
        foreach (ArcadeWorldCardViewModel card in Worlds)
        {
            card.Dispose();
        }

        Worlds.Clear();
    }

    private void ShowEconomy()
    {
        Coins = _economy.Wallet.Coins;
        Bank.Clear();
        foreach (ConsumableDefinition consumable in _economy.Economy.Consumables)
        {
            int count = _economy.Bank.CountOf(consumable.Id);
            if (count > 0)
            {
                Bank.Add(new ArcadeBankItemViewModel(consumable, count));
            }
        }

        OnPropertyChanged(nameof(IsBankEmpty));
        OnPropertyChanged(nameof(BankPreview));
        OnPropertyChanged(nameof(BankRemainder));
    }

    private void Play(ArcadeWorld world) => StartRun(ArcadeLaunchRequest.LevelRun(world.Id, BoardSeed.CreateRandom()));

    private void EnterRun(ArcadeLaunchRequest request)
    {
        IsEnteringRun = true;
        try
        {
            _launch.Request(request);
            _navigation.NavigateTo<ArcadeGameViewModel>();
        }
        finally
        {
            if (!_disposed)
            {
                IsEnteringRun = false;
            }
        }
    }

    // The player's first run waits behind the Arcade primer; every later one starts at once.
    private void StartRun(ArcadeLaunchRequest request)
    {
        if (_openingRun || IsEnteringRun || ShowPrimer || _disposed)
        {
            return;
        }

        if (_onboarding is null)
        {
            EnterRun(request);
            return;
        }

        _openingRun = true;
        _ = StartRunAsync(request);
    }

    private async Task StartRunAsync(ArcadeLaunchRequest request)
    {
        try
        {
            bool needsPrimer = await _onboarding!.NeedsArcadePrimerAsync().ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            if (!needsPrimer)
            {
                EnterRun(request);
                return;
            }

            OpeningPoints = request.Mode switch
            {
                ArcadeMode.Endless => [PrimerPoints[0], "Each word adds time. The clock runs faster with each wave.", "Earn a coin for every 500 points. Your best score and longest run are saved.", PrimerPoints[3]],
                ArcadeMode.WeeklyGauntlet => [PrimerPoints[0], "Three seeded stages make up this week's course. Meet each target to advance.", "Everyone plays the same boards. Your tools stay in the bank.", "Finishing puts your score in this week's local standings."],
                ArcadeMode.BossRush => [PrimerPoints[0], "Face the bosses from the worlds you have cleared. Scoring words damage the boss.", "Watch the attack countdown on the left. The next fight starts without a shop.", PrimerPoints[3]],
                _ => PrimerPoints,
            };
            OnPropertyChanged(nameof(OpeningPoints));
            _pendingRun = request;
            ShowPrimer = true;
        }
        finally
        {
            _openingRun = false;
        }
    }

    private async Task ContinueFromPrimerAsync()
    {
        if (!ShowPrimer || _openingRun)
        {
            return;
        }

        _openingRun = true;
        try
        {
            ArcadeLaunchRequest? request = _pendingRun;
            _pendingRun = null;
            await _onboarding!.MarkArcadePrimerSeenAsync().ConfigureAwait(true);
            if (!_disposed && request is not null)
            {
                ShowPrimer = false;
                EnterRun(request);
            }
        }
        finally
        {
            _openingRun = false;
        }
    }

    private ArcadeChallenge WeeklyCourse() => ArcadeChallenge.Weekly(_progress.Catalog, DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime));

    private async Task RefreshWeeklyAsync()
    {
        if (!_progress.Catalog.Worlds.Any(world => world.Levels.Count >= 10))
        {
            return;
        }

        ArcadeChallenge course = WeeklyCourse();
        IReadOnlyList<ArcadeRunRecord> top = await _progress.GetWeeklyScoresAsync(course.World.Id).ConfigureAwait(true);
        WeeklyScores = top.Count == 0 ? "Your first finish starts this week’s standings." : string.Join("   ·   ", top.Take(5).Select((r, i) => $"#{i + 1}  {r.Score:N0}"));
        OnPropertyChanged(nameof(WeeklyScores));
    }

    private void PlayWeekly()
    {
        if (!IsLoading)
        {
            OpenCourse(WeeklyCourse());
        }
    }

    private void PlayRush()
    {
        if (_standing is not null && ArcadeChallenge.Rush(_standing, BoardSeed.CreateRandom()) is { } rush)
        {
            OpenCourse(rush);
        }
    }

    private void OpenCourse(ArcadeChallenge challenge) => StartRun(ArcadeLaunchRequest.ForChallenge(challenge));

    // Endless wears the furthest world the player has reached, so its scenery grows with their progress; until the
    // progress is in, that world isn't known, and a run started then would wear the first world all the way through.
    private void PlayEndless()
    {
        if (IsLoading)
        {
            return;
        }

        StartRun(ArcadeLaunchRequest.Endless(BoardSeed.CreateRandom(), _furthestWorldId));
    }
}
