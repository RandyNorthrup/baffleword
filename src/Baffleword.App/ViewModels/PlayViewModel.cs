// <copyright file="PlayViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Avalonia.Threading;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the Play hub: every way to start a round. Today's Dailies come first (three boards, the streak and the
/// time to the next Dailies), then the play styles (Tournament with one card per board, Casual with one card per board,
/// a Custom card that opens the Custom setup screen), then the Variants row (Numbers and Cipher on a chosen board,
/// under Tournament rules), then "Play a board code". The Daily and each play style have a Scape button that opens the
/// picker of the scape their rounds show (Casual and Custom share one); one picker is open at a time, over the hub.
/// </summary>
public sealed class PlayViewModel : ViewModelBase, IDisposable, IEscapeHandler
{
    /// <summary>The Variants section's title.</summary>
    public const string VariantsTitle = "Variants";

    /// <summary>The Variants section's description.</summary>
    public const string VariantsDescription =
        "The same boards, timers and scoring as Tournament, with the letters shown another way. Each variant has its own high-score table.";

    /// <summary>The Daily section's title.</summary>
    public const string DailyTitle = "Daily";

    /// <summary>The Tournament section's title.</summary>
    public const string TournamentTitle = "Tournament";

    /// <summary>The Casual section's title.</summary>
    public const string CasualTitle = "Casual";

    /// <summary>The Custom section's title.</summary>
    public const string CustomTitle = "Custom";

    /// <summary>The Custom card's action label.</summary>
    public const string CustomAction = "Set Up";

    /// <summary>The Arcade section's title.</summary>
    public const string ArcadeTitle = "Arcade";

    /// <summary>The Arcade section's description.</summary>
    public const string ArcadeDescription =
        "A living board: used tiles burst and new letters drop in. Clear world levels for stars, or last as long as you can in Endless.";

    /// <summary>The Arcade card's action label.</summary>
    public const string ArcadeAction = "Open the Arcade";

    /// <summary>The note shown when the clock is behind the last completed Daily.</summary>
    public const string ClockBehindNote =
        "Your clock is set earlier than your last Daily, so today's Dailies won't change your streak.";

    private const string TournamentDescription = "The classic game: official timers and word lengths, ranked on the high-score tables.";
    private const string CasualDescription = "No timer, find them all. Hints help when you're stuck. Unranked.";
    private const string CustomDescription = "Your own board, timer, word length and hints. Unranked.";
    private const string CustomCardDescription = "Pick the board, the timer (or none), the shortest word and hints.";
    private static readonly TimeSpan _countdownInterval = TimeSpan.FromSeconds(1);

    private readonly INavigationService _navigation;
    private readonly IGameSession _session;
    private readonly IDailyService _daily;
    private readonly Data.Repositories.MathHistory? _math;
    private readonly IClipboardService _clipboard;
    private readonly ILogger<PlayViewModel> _logger;
    private readonly IErrorBanner? _errors;
    private readonly IOnboarding? _onboarding;
    private readonly Looks.ILookService _looks;
    private readonly ObservableCollection<SetupCardViewModel> _customCards;
    private readonly DispatcherTimer _countdown;
    private DateOnly _dailyDate;
    private DailyDay? _day;
    private string _countdownText = string.Empty;
    private ScapePickerViewModel? _openPicker;
    private bool _isLaunching;
    private bool _isReloading;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="session">The game session that a card selects its setup in.</param>
    /// <param name="daily">The Daily: today's boards, the attempts spent and the streak.</param>
    /// <param name="clipboard">The clipboard a Daily result is shared through.</param>
    /// <param name="looks">The look service, whose scapes each play style's picker offers.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="errors">The error banner, which says when the Dailies can't be read or a round can't start.</param>
    /// <param name="onboarding">The tracing tutorial, which the first Play opens before its round.</param>
    /// <param name="math">Local Daily Math history.</param>
    public PlayViewModel(INavigationService navigation, IGameSession session, IDailyService daily, IClipboardService clipboard, Looks.ILookService looks, ILogger<PlayViewModel> logger, IErrorBanner? errors = null, IOnboarding? onboarding = null, Data.Repositories.MathHistory? math = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _daily = daily ?? throw new ArgumentNullException(nameof(daily));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _errors = errors;
        _onboarding = onboarding;
        _math = math;
        TournamentScape = Picker(Looks.ScapeFamily.Tournament, looks);
        CasualScape = Picker(Looks.ScapeFamily.Casual, looks);
        DailyScape = Picker(Looks.ScapeFamily.Daily, looks);

        SetupCardViewModel[] tournamentCards =
        [
            BoardCard(GameSetup.Tournament(GameMode.Standard), "The classic board: quick rounds and plenty of short words."),
            BoardCard(GameSetup.Tournament(GameMode.BigBoard), "More dice and more room, and only longer words count."),
            BoardCard(GameSetup.Tournament(GameMode.SuperBoard), "The biggest board, with letter-pair dice and blocked squares."),
        ];
        SetupCardViewModel[] casualCards =
        [
            BoardCard(GameSetup.Casual(GameMode.Standard), "A relaxed 4 × 4: every word is there to find."),
            BoardCard(GameSetup.Casual(GameMode.BigBoard), "More to discover, in words of four letters or more."),
            BoardCard(GameSetup.Casual(GameMode.SuperBoard), "The biggest hunt, with letter-pair dice and blocked squares."),
        ];
        _customCards = [CustomCard(CustomRules.DefaultSetup)];
        Sections =
        [
            new PlaySectionViewModel(TournamentTitle, TournamentDescription, tournamentCards, TournamentScape),
            new PlaySectionViewModel(CasualTitle, CasualDescription, casualCards, CasualScape),
            new PlaySectionViewModel(CustomTitle, CustomDescription, _customCards, CasualScape),
        ];
        VariantCards =
        [
            new VariantCardViewModel(GameVariants.Numbers, "Every letter is its number, A = 1 to Z = 26. Found words show in letters.", LaunchAsync),
            new VariantCardViewModel(GameVariants.Cipher, "Every letter is a secret symbol. Each word you find reveals its letters across the board.", LaunchAsync),
        ];
        BoardCode = new BoardCodeEntryViewModel(PlayCodeAsync, _clipboard.GetTextAsync);
        BackCommand = new RelayCommand(OnBack);
        OnlineCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<OnlineLobbyViewModel>());
        MathCommand = new RelayCommand(() => _navigation.NavigateTo<MathGameViewModel>());
        ArcadeCommand = new RelayCommand(() => _navigation.NavigateTo<ArcadeHubViewModel>());

        _dailyDate = _daily.Today;
        DailyCards = [.. _daily.Boards.Select(board => DailyCard(board, _dailyDate, result: null, streak: 0))];
        UpdateCountdown();
        _countdown = new DispatcherTimer { Interval = _countdownInterval };
        _countdown.Tick += OnCountdownTick;
        _countdown.Start();
        LoadTask = LoadAsync();
    }

    /// <summary>
    /// Gets today's Daily cards: Standard, Big Board and Super Board.
    /// </summary>
    public ObservableCollection<DailyCardViewModel> DailyCards { get; }

    /// <summary>
    /// Gets the date of the Dailies shown.
    /// </summary>
    public DateOnly DailyDate => _dailyDate;

    /// <summary>
    /// Gets the Dailies' date for display, for example "Tuesday, October 20".
    /// </summary>
    public string DailyDateText => FormatDailyDate(_dailyDate);

    /// <summary>
    /// Gets the live streak, for example "5-day streak", or "No streak yet".
    /// </summary>
    public string StreakText => RoundResultsViewModel.FormatStreak(_day?.CurrentStreak ?? 0);

    /// <summary>Gets the current Daily Math streak when one is active.</summary>
    public string MathStreakText { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the best streak, for example "Best 12".
    /// </summary>
    public string BestStreakText => string.Create(CultureInfo.InvariantCulture, $"Best {_day?.Streak.Best ?? 0}");

    /// <summary>
    /// Gets a value indicating whether there is a best streak to show (at least one Daily completed).
    /// </summary>
    public bool HasBestStreak => (_day?.Streak.Best ?? 0) > 0;

    /// <summary>
    /// Gets a value indicating whether the clock is behind the last completed Daily: today's Dailies won't change the
    /// streak, and the hub says so.
    /// </summary>
    public bool IsClockBehind => _day?.IsClockBehind ?? false;

    /// <summary>
    /// Gets the time to the next Dailies, for example "New boards in 4:12:09".
    /// </summary>
    public string CountdownText
    {
        get => _countdownText;
        private set => SetProperty(ref _countdownText, value);
    }

    /// <summary>
    /// Gets the hub's play-style sections, in display order: Tournament, Casual, Custom.
    /// </summary>
    public IReadOnlyList<PlaySectionViewModel> Sections { get; }

    /// <summary>
    /// Gets the Custom card: it shows the player's last Custom rules and opens the Custom setup screen.
    /// </summary>
    public SetupCardViewModel CustomCardViewModel => _customCards[0];

    /// <summary>
    /// Gets the Variants row's quick cards: Numbers, then Cipher.
    /// </summary>
    public IReadOnlyList<VariantCardViewModel> VariantCards { get; }

    /// <summary>
    /// Gets "Play a board code": the code box, checked as the player types.
    /// </summary>
    public BoardCodeEntryViewModel BoardCode { get; }

    /// <summary>
    /// Gets the command to go back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>
    /// Gets the command that opens the Arcade hub.
    /// </summary>
    public ICommand ArcadeCommand { get; }

    /// <summary>Gets the command that opens math puzzles and offline practice.</summary>
    public ICommand MathCommand { get; }

    /// <summary>Gets the opt-in online play screen.</summary>
    public ICommand OnlineCommand { get; }

    /// <summary>
    /// Gets the task that completes once the Daily cards show today's results, the Custom card shows the last Custom
    /// rules and the last-played card is marked.
    /// </summary>
    public Task LoadTask { get; private set; }

    /// <summary>
    /// Gets the picker of the scape Tournament rounds show.
    /// </summary>
    public ScapePickerViewModel TournamentScape { get; }

    /// <summary>
    /// Gets the picker of the scape Casual and Custom rounds show.
    /// </summary>
    public ScapePickerViewModel CasualScape { get; }

    /// <summary>
    /// Gets the picker of the scape the Daily and Practice rounds show.
    /// </summary>
    public ScapePickerViewModel DailyScape { get; }

    /// <summary>
    /// Gets the picker open over the hub, or <see langword="null"/> when none is.
    /// </summary>
    public ScapePickerViewModel? OpenPicker
    {
        get
        {
            return _openPicker;
        }

        private set
        {
            if (SetProperty(ref _openPicker, value))
            {
                OnPropertyChanged(nameof(IsPickerOpen));
                OnPropertyChanged(nameof(IsHubEnabled));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a scape picker is open over the hub.
    /// </summary>
    public bool IsPickerOpen => _openPicker is not null;

    /// <summary>
    /// Gets a value indicating whether the hub itself takes input: not while a scape picker is open over it.
    /// </summary>
    public bool IsHubEnabled => _openPicker is null;

    /// <summary>
    /// Formats a Daily's date for display: the weekday, month and day, for example "Tuesday, October 20".
    /// </summary>
    /// <param name="date">The date.</param>
    /// <returns>The display text.</returns>
    public static string FormatDailyDate(DateOnly date) => date.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);

    /// <summary>
    /// Formats the time to the next Dailies: "New boards in 4:12:09".
    /// </summary>
    /// <param name="left">The time left.</param>
    /// <returns>The display text.</returns>
    public static string FormatCountdown(TimeSpan left)
    {
        TimeSpan clamped = left < TimeSpan.Zero ? TimeSpan.Zero : left;
        int hours = (int)clamped.TotalHours;
        return string.Create(CultureInfo.InvariantCulture, $"New boards in {hours}:{clamped.Minutes:00}:{clamped.Seconds:00}");
    }

    /// <summary>
    /// Answers Escape: closes the scape picker when one is open (the picker answers it first while it has the focus),
    /// otherwise goes back.
    /// </summary>
    /// <returns><see langword="true"/> when the hub did either.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(_openPicker?.CloseCommand ?? BackCommand);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _countdown.Stop();
        _countdown.Tick -= OnCountdownTick;
        foreach (ScapePickerViewModel picker in new[] { TournamentScape, CasualScape, DailyScape })
        {
            picker.PropertyChanged -= OnPickerPropertyChanged;
            picker.Dispose();
        }
    }

    /// <summary>
    /// Moves the countdown on, and shows the new Dailies once the local date has changed.
    /// </summary>
    internal void Tick()
    {
        if (_disposed)
        {
            return;
        }

        UpdateCountdown();
        if (_daily.Today != _dailyDate && !_isReloading)
        {
            // A new day can open or close a season, so the Scape buttons read their scapes again.
            foreach (ScapePickerViewModel picker in new[] { TournamentScape, CasualScape, DailyScape })
            {
                picker.Refresh();
            }

            LoadTask = ReloadDailyAsync();
        }
    }

    private ScapePickerViewModel Picker(Looks.ScapeFamily family, Looks.ILookService looks)
    {
        var picker = new ScapePickerViewModel(family, looks, _logger);
        picker.PropertyChanged += OnPickerPropertyChanged;
        return picker;
    }

    // One picker is open at a time: opening one is what the hub shows over itself.
    private void OnPickerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ScapePickerViewModel.IsOpen) || sender is not ScapePickerViewModel picker)
        {
            return;
        }

        if (picker.IsOpen)
        {
            if (_openPicker is { } other && !ReferenceEquals(other, picker))
            {
                other.CloseCommand.Execute(null);
            }

            OpenPicker = picker;
        }
        else if (ReferenceEquals(_openPicker, picker))
        {
            OpenPicker = null;
        }
    }

    private SetupCardViewModel BoardCard(GameSetup setup, string description) =>
        new(setup, GameViewModel.GetModeDisplayName(setup.Board), description, LaunchAsync);

    private SetupCardViewModel CustomCard(GameSetup rules) =>
        new(rules, CustomTitle, CustomCardDescription, _ => OpenCustomSetupAsync(), CustomAction);

    private DailyCardViewModel DailyCard(GameMode board, DateOnly date, DailyResult? result, int streak) =>
        new(board, date, result, streak, LaunchAsync, _clipboard.SetTextAsync);

    private async Task LoadAsync()
    {
        await LoadDailyAsync().ConfigureAwait(true);
        try
        {
            if (await _session.LoadLastSetupAsync(PlayStyle.Custom).ConfigureAwait(true) is { } lastCustom)
            {
                _customCards[0] = CustomCard(lastCustom);
                OnPropertyChanged(nameof(CustomCardViewModel));
            }

            GameSetup? last = await _session.LoadLastSetupAsync().ConfigureAwait(true);
            foreach (SetupCardViewModel card in Sections.SelectMany(section => section.Cards))
            {
                card.IsLastPlayed = last is not null && card.Setup == last;
            }

            // A variant card opens on the board the player last played it on.
            foreach (VariantCardViewModel card in VariantCards)
            {
                bool lastPlayed = last is { Style: PlayStyle.Tournament, IsSeeded: false } && last.DisplayVariant == card.Variant;
                if (lastPlayed)
                {
                    card.SelectBoard(last!.Board);
                }

                card.IsLastPlayed = lastPlayed;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error marking the last-played setup");
        }
    }

    private async Task LoadDailyAsync()
    {
        DateOnly date = _daily.Today;
        try
        {
            DailyDay day = await _daily.GetDayAsync(date).ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            _dailyDate = date;
            _day = day;
            DailyCards.Clear();
            foreach (GameMode board in _daily.Boards)
            {
                DailyCards.Add(DailyCard(board, date, day.ResultFor(board), day.CurrentStreak));
            }

            OnPropertyChanged(nameof(DailyDate));
            OnPropertyChanged(nameof(DailyDateText));
            OnPropertyChanged(nameof(StreakText));
            OnPropertyChanged(nameof(BestStreakText));
            OnPropertyChanged(nameof(HasBestStreak));
            OnPropertyChanged(nameof(IsClockBehind));
            if (_math is not null)
            {
                int streak = await _math.StreakAsync(date).ConfigureAwait(true);
                MathStreakText = streak > 0 ? $"Math · {streak}-day streak" : string.Empty;
                OnPropertyChanged(nameof(MathStreakText));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading the Dailies of {Date}", date);
            _errors?.Show(ErrorMessages.DailiesLoadFailed);
        }
    }

    private async Task ReloadDailyAsync()
    {
        _isReloading = true;
        try
        {
            await LoadDailyAsync().ConfigureAwait(true);
        }
        finally
        {
            _isReloading = false;
        }
    }

    private void UpdateCountdown() => CountdownText = FormatCountdown(_daily.TimeUntilNextDaily);

    private void OnCountdownTick(object? sender, EventArgs e) => Tick();

    // A Numbers or Cipher code plays its board with its variant, so a Cipher code brings back the whole puzzle.
    private Task PlayCodeAsync(BoardCode code) => LaunchAsync(GameSetup.Tournament(code.Board, code.Seed, code.Variant));

    private async Task LaunchAsync(GameSetup setup)
    {
        // A double click must start one round, not two.
        if (_isLaunching)
        {
            return;
        }

        _isLaunching = true;
        try
        {
            // The first Play opens the tracing tutorial, which then plays this round.
            if (_onboarding is not null && await _onboarding.NeedsTracingAsync().ConfigureAwait(true))
            {
                _onboarding.Request(setup, TutorialReturn.PlayRound);
                _navigation.NavigateTo<TutorialViewModel>();
                return;
            }

            // The round's look loads as the card is pressed, so its screen opens on it at once.
            _looks.Preload(Looks.LookContext.Round(setup.Style));
            await _session.SelectAsync(setup).ConfigureAwait(true);
            _navigation.NavigateTo<GameViewModel>();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a {Setup} round", setup);
            _errors?.Show(ErrorMessages.RoundStartFailed);
            _isLaunching = false;
        }
    }

    private Task OpenCustomSetupAsync()
    {
        _navigation.NavigateTo<CustomSetupViewModel>();
        return Task.CompletedTask;
    }

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
