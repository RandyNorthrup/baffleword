// <copyright file="RoundResultsViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Results;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the round results view. "New Round" replays the finished round's setup, and every round's board can be
/// copied as a board code.
/// </summary>
/// <remarks>
/// <para>
/// Casual results lead with how much of the board was found and how many hints were used; Custom results show the
/// round's rules. The New High Score banner only ever shows for ranked rounds: Casual, Custom and Practice are unranked.
/// </para>
/// <para>
/// A Daily's results show the streak and offer Share (a spoiler-free summary for the clipboard) and Practice This Board
/// (an unranked replay) instead of New Round: a Daily has one attempt.
/// </para>
/// <para>
/// A Numbers or Cipher round names its variant under the title, and its board code carries the variant. Numbers lists
/// each found word with its numbers. Cipher reports how many of the board's letters the player revealed and shows the
/// whole key, now revealed, marking the letters that stayed hidden.
/// </para>
/// </remarks>
public sealed class RoundResultsViewModel : ViewModelBase, IEscapeHandler
{
    /// <summary>The note shown after a board code is copied.</summary>
    public const string CodeCopiedText = "Board code copied";

    /// <summary>The note shown after a Daily result is copied for sharing.</summary>
    public const string ShareCopiedText = "Copied! Paste it anywhere to share.";

    /// <summary>The note shown when the clipboard can't be used.</summary>
    public const string CopyFailedText = "Couldn't reach the clipboard. Try again.";

    /// <summary>The award card's rosette label for a score that entered its top 50.</summary>
    public const string NewHighScoreLabel = "New High Score!";

    /// <summary>The award card's rosette label for every other round.</summary>
    public const string WellPlayedLabel = "Well Played!";

    private readonly INavigationService _navigation;
    private readonly IGameSession _session;
    private readonly IClipboardService _clipboard;
    private readonly ILogger<RoundResultsViewModel> _logger;
    private string _onlineResult = string.Empty;
    private RankedTicket? _competition;
    private GameSetup? _roundSetup;
    private BoardCode? _boardCode;
    private BoardCode? _shownCode;
    private DailyCompletion? _daily;
    private bool _isStartingNewRound;
    private TrophyMoment? _trophy;
    private int _score;
    private int _wordsFound;
    private double _completionPercentage;
    private string _longestWord = string.Empty;
    private int _totalPossibleWords;
    private bool _isNewHighScore;
    private string _modeName = string.Empty;
    private int _missedCount;
    private int _hintsUsed;
    private string _copyStatusText = string.Empty;
    private string _shareStatusText = string.Empty;
    private CipherKeyViewModel? _cipherKey;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoundResultsViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="session">The game session that "New Round" selects the finished round's setup in.</param>
    /// <param name="clipboard">The clipboard that board codes and Daily results are copied to.</param>
    /// <param name="logger">The logger instance.</param>
    public RoundResultsViewModel(INavigationService navigation, IGameSession session, IClipboardService clipboard, ILogger<RoundResultsViewModel> logger)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        NewRoundCommand = new RelayCommand(() => _ = StartNewRoundAsync(), () => !IsDaily);
        MainMenuCommand = new RelayCommand(OnMainMenu);
        PlayHubCommand = new RelayCommand(OnPlayHub);
        EditRulesCommand = new RelayCommand(OnEditRules, () => IsCustom);
        CopyBoardCodeCommand = new RelayCommand(() => _ = CopyBoardCodeAsync(), () => HasBoardCode);
        ShareCommand = new RelayCommand(() => _ = ShareAsync(), () => HasShareText);
        PracticeCommand = new RelayCommand(() => _ = PracticeAsync(), () => IsDaily && _boardCode is not null);
        FoundWords = [];
        MissedWords = [];
    }

    /// <summary>Gets the server-verified competition result.</summary>
    public string OnlineResult { get => _onlineResult; internal set => SetProperty(ref _onlineResult, value); }

    /// <summary>
    /// Gets the final score.
    /// </summary>
    public int Score
    {
        get => _score;
        private set => SetProperty(ref _score, value);
    }

    /// <summary>
    /// Gets the number of words found.
    /// </summary>
    public int WordsFound
    {
        get => _wordsFound;
        private set => SetProperty(ref _wordsFound, value);
    }

    /// <summary>
    /// Gets the completion percentage.
    /// </summary>
    public double CompletionPercentage
    {
        get => _completionPercentage;
        private set => SetProperty(ref _completionPercentage, value);
    }

    /// <summary>
    /// Gets the longest word found.
    /// </summary>
    public string LongestWord
    {
        get => _longestWord;
        private set => SetProperty(ref _longestWord, value);
    }

    /// <summary>
    /// Gets the total possible words on the board.
    /// </summary>
    public int TotalPossibleWords
    {
        get
        {
            return _totalPossibleWords;
        }

        private set
        {
            if (SetProperty(ref _totalPossibleWords, value))
            {
                OnPropertyChanged(nameof(MissedWordsHeader));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the round's score was recorded as a new high score.
    /// </summary>
    public bool IsNewHighScore
    {
        get => _isNewHighScore;
        private set => SetProperty(ref _isNewHighScore, value);
    }

    /// <summary>
    /// Gets the award card's rosette label: "New High Score!" for a score that entered its top 50, otherwise
    /// "Well Played!".
    /// </summary>
    public string RosetteLabel => IsNewHighScore ? NewHighScoreLabel : WellPlayedLabel;

    /// <summary>
    /// Gets the round's big moment, which opens the trophy stage in place of the award card, or <see langword="null"/>
    /// when the results are the award card.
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
                OnPropertyChanged(nameof(TrophyHeading));
                OnPropertyChanged(nameof(ShowsStreakText));
            }
        }
    }

    /// <summary>Gets a value indicating whether the results open the trophy stage (a big moment).</summary>
    public bool IsTrophyStage => _trophy is not null;

    /// <summary>Gets the trophy stage's heading, for example "New Best Score!"; empty without a big moment.</summary>
    public string TrophyHeading => _trophy?.Heading ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether the Daily's streak chip names the streak: not when the trophy stage's ribbon
    /// already says it, so a moment is said once (the chip then keeps the best streak).
    /// </summary>
    public bool ShowsStreakText => _trophy?.Kind != TrophyMomentKind.DailyStreak;

    /// <summary>
    /// Gets the display name of the round's game mode.
    /// </summary>
    public string ModeName
    {
        get => _modeName;
        private set => SetProperty(ref _modeName, value);
    }

    /// <summary>
    /// Gets the number of words on the board the player did not find.
    /// </summary>
    public int MissedCount
    {
        get
        {
            return _missedCount;
        }

        private set
        {
            if (SetProperty(ref _missedCount, value))
            {
                OnPropertyChanged(nameof(MissedWordsHeader));
            }
        }
    }

    /// <summary>
    /// Gets the header for the missed-words section.
    /// </summary>
    public string MissedWordsHeader => $"Words You Missed ({MissedCount} of {TotalPossibleWords})";

    /// <summary>
    /// Gets the play style the round was played in, or Tournament before results are loaded.
    /// </summary>
    public PlayStyle Style => _roundSetup?.Style ?? PlayStyle.Tournament;

    /// <summary>
    /// Gets the display name of the round's play style, for example "Casual", or "Seeded" for a board-code round.
    /// </summary>
    public string StyleName => _competition?.DisplayName ?? (_roundSetup is { } setup ? GameViewModel.GetSetupDisplayName(setup) : GameViewModel.GetStyleDisplayName(Style));

    /// <summary>
    /// Gets the line under the title: the play style and the board, for example "Casual · Big Board", and for a Daily
    /// its date, for example "Daily · Standard · Tuesday, October 20".
    /// </summary>
    public string SubtitleText
    {
        get
        {
            string text = string.IsNullOrEmpty(ModeName) ? StyleName : StyleName + " · " + ModeName;
            return _roundSetup?.DailyDate is { } date ? text + " · " + PlayViewModel.FormatDailyDate(date) : text;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the round was a Daily: its results show the streak, Share and Practice This
    /// Board, and there is no New Round (a Daily has one attempt).
    /// </summary>
    public bool IsDaily => Style == PlayStyle.Daily;

    /// <summary>
    /// Gets a value indicating whether this screen shows a Daily that was just completed and recorded: the streak
    /// moved, and the Daily-complete flourish plays.
    /// </summary>
    public bool IsDailyComplete => _daily is { Recorded: true };

    /// <summary>
    /// Gets the streak after this Daily, for example "5-day streak"; empty outside a Daily.
    /// </summary>
    public string StreakText => _daily is { } daily ? FormatStreak(daily.CurrentStreak) : string.Empty;

    /// <summary>
    /// Gets the best streak, for example "Best 12"; empty outside a Daily.
    /// </summary>
    public string BestStreakText => _daily is { } daily ? string.Create(CultureInfo.InvariantCulture, $"Best {daily.Streak.Best}") : string.Empty;

    /// <summary>
    /// Gets the spoiler-free text Share copies (<see cref="DailyShareText"/>); empty outside a Daily.
    /// </summary>
    public string ShareText => _daily?.ShareText ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether there is a Daily result to share.
    /// </summary>
    public bool HasShareText => ShareText.Length > 0;

    /// <summary>
    /// Gets what happened when the result was last copied for sharing; empty until then.
    /// </summary>
    public string ShareStatusText
    {
        get => _shareStatusText;
        private set => SetProperty(ref _shareStatusText, value);
    }

    /// <summary>
    /// Gets the round's board code, for example "4-0K3M-9X2Q-HT7B-1K"; empty when the board has no seed, and for a Daily
    /// or a Practice of one, whose board is never shown as a code.
    /// </summary>
    public string BoardCodeText => _shownCode?.Text ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether the round's board can be shared as a board code: every seeded round except a Daily
    /// and a Practice of one.
    /// </summary>
    public bool HasBoardCode => _shownCode is not null;

    /// <summary>
    /// Gets what happened when the board code was last copied; empty until then.
    /// </summary>
    public string CopyStatusText
    {
        get => _copyStatusText;
        private set => SetProperty(ref _copyStatusText, value);
    }

    /// <summary>
    /// Gets the label of the button that plays again: "Play Again" when it replays the same board (a board code or a
    /// Practice), "New Round" for a fresh board.
    /// </summary>
    public string NewRoundText => (_competition, _roundSetup) switch
    {
        (not null, _) => "Online Play",
        (_, { IsSeeded: true }) => "Play Again",
        _ => "New Round",
    };

    /// <summary>
    /// Gets the command that copies the board code.
    /// </summary>
    public ICommand CopyBoardCodeCommand { get; }

    /// <summary>
    /// Gets the command that copies the Daily result to share (Daily only).
    /// </summary>
    public ICommand ShareCommand { get; }

    /// <summary>
    /// Gets the command that replays the Daily's board unranked (Daily only).
    /// </summary>
    public ICommand PracticeCommand { get; }

    /// <summary>
    /// Gets the command that opens the Play hub.
    /// </summary>
    public ICommand PlayHubCommand { get; }

    /// <summary>
    /// Gets a value indicating whether the round was ranked (it could set a high score).
    /// </summary>
    public bool IsRanked => _roundSetup?.IsRanked ?? true;

    /// <summary>
    /// Gets a value indicating whether the round was Casual: its results lead with completion and hints.
    /// </summary>
    public bool IsCasual => Style == PlayStyle.Casual;

    /// <summary>
    /// Gets a value indicating whether the round was not Casual: its results lead with the score.
    /// </summary>
    public bool IsScoreFirst => !IsCasual;

    /// <summary>
    /// Gets a value indicating whether the round was Custom: its results show its rules.
    /// </summary>
    public bool IsCustom => Style == PlayStyle.Custom;

    /// <summary>
    /// Gets the Custom round's rules in one line, for example "6 × 6 · 10:00 timer · words of 5+ letters · hints off",
    /// with its variant at the end when it had one; empty for other styles.
    /// </summary>
    public string RulesText => _roundSetup is { Style: PlayStyle.Custom } setup
        ? CustomSetupViewModel.DescribeRules(setup.Board, setup.TimerDuration, setup.MinimumWordLength, setup.HintsEnabled, setup.Variants)
        : string.Empty;

    /// <summary>
    /// Gets the round's display variant: <see cref="GameVariants.Numbers"/>, <see cref="GameVariants.Cipher"/>, or
    /// <see cref="GameVariants.None"/> for plain letters.
    /// </summary>
    public GameVariants DisplayVariant => _roundSetup?.DisplayVariant ?? GameVariants.None;

    /// <summary>
    /// Gets the variant's name, "Numbers" or "Cipher"; empty for plain letters.
    /// </summary>
    public string VariantName => VariantRules.NameOf(DisplayVariant);

    /// <summary>
    /// Gets a value indicating whether the round was played with numbers: each found word shows its numbers.
    /// </summary>
    public bool IsNumbers => DisplayVariant == GameVariants.Numbers;

    /// <summary>
    /// Gets a value indicating whether the round was a Cipher round: the results show the reveals and the whole key.
    /// </summary>
    public bool IsCipher => DisplayVariant == GameVariants.Cipher;

    /// <summary>
    /// Gets the Cipher round's whole key, every letter on the board shown now, the ones the player never revealed marked;
    /// <see langword="null"/> outside Cipher.
    /// </summary>
    public CipherKeyViewModel? CipherKey
    {
        get => _cipherKey;
        private set => SetProperty(ref _cipherKey, value);
    }

    /// <summary>
    /// Gets the lines of the Cipher round's whole key, A to Z; empty outside Cipher.
    /// </summary>
    public IReadOnlyList<CipherKeyEntryViewModel> CipherKeyEntries => _cipherKey?.Entries ?? [];

    /// <summary>
    /// Gets a value indicating whether the player revealed every letter on the board (Codebreaker).
    /// </summary>
    public bool IsCipherSolved => _cipherKey is { IsComplete: true };

    /// <summary>
    /// Gets how much of the key the player revealed, for example "You revealed 11 of the board's 14 letters." or
    /// "You revealed all 14 of the board's letters."; empty outside Cipher.
    /// </summary>
    public string CipherSummaryText
    {
        get
        {
            if (_cipherKey is not { } key)
            {
                return string.Empty;
            }

            return key.IsComplete
                ? string.Create(CultureInfo.InvariantCulture, $"You revealed all {key.BoardLetterCount} of the board's letters.")
                : string.Create(CultureInfo.InvariantCulture, $"You revealed {key.RevealedCount} of the board's {key.BoardLetterCount} letters.");
        }
    }

    /// <summary>
    /// Gets a value indicating whether the round allowed hints, so the results report how many were used.
    /// </summary>
    public bool ShowsHints => _roundSetup?.HintsEnabled ?? false;

    /// <summary>
    /// Gets the number of hints used in the round.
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
                OnPropertyChanged(nameof(HintsUsedText));
            }
        }
    }

    /// <summary>
    /// Gets the hints line, for example "No hints used" or "3 hints used".
    /// </summary>
    public string HintsUsedText => HintsUsed switch
    {
        0 => "No hints used",
        1 => "1 hint used",
        _ => string.Create(CultureInfo.InvariantCulture, $"{HintsUsed} hints used"),
    };

    /// <summary>
    /// Gets the completion as a fraction from 0 to 1, for the Casual completion bar.
    /// </summary>
    public double CompletionFraction => Math.Clamp(CompletionPercentage / 100.0, 0.0, 1.0);

    /// <summary>
    /// Gets the words found against the board's total, for example "37 of 47 words".
    /// </summary>
    public string FoundOfTotalText => string.Create(CultureInfo.InvariantCulture, $"{WordsFound} of {TotalPossibleWords} words");

    /// <summary>
    /// Gets a value indicating whether every word on the board was found.
    /// </summary>
    public bool IsFullSweep => TotalPossibleWords > 0 && MissedCount == 0 && WordsFound >= TotalPossibleWords;

    /// <summary>
    /// Gets the results title: "Board Cleared!" for a full sweep, "Board Finished!" for another Casual round, and
    /// "Round Complete!" otherwise.
    /// </summary>
    public string TitleText
    {
        get
        {
            if (IsFullSweep)
            {
                return "Board Cleared!";
            }

            if (IsDaily)
            {
                return "Daily Complete!";
            }

            return IsCasual ? "Board Finished!" : "Round Complete!";
        }
    }

    /// <summary>
    /// Gets the note shown for an unranked round; empty for a ranked one.
    /// </summary>
    public string UnrankedNote
    {
        get
        {
            if (IsRanked)
            {
                return string.Empty;
            }

            return Style == PlayStyle.Practice
                ? "Practice rounds are unranked: they count toward your statistics, never the high-score tables, the Daily records or your streak."
                : GameViewModel.GetStyleDisplayName(Style) + " rounds are unranked: they count toward your statistics and achievements, not the high-score tables.";
        }
    }

    /// <summary>
    /// Gets the command that opens the Custom setup screen to change the rules (Custom rounds only).
    /// </summary>
    public ICommand EditRulesCommand { get; }

    /// <summary>
    /// Gets the words the player found, longest first then alphabetical.
    /// </summary>
    public ObservableCollection<WordResult> FoundWords { get; }

    /// <summary>
    /// Gets the words the player missed, longest first then alphabetical.
    /// </summary>
    public ObservableCollection<string> MissedWords { get; }

    /// <summary>
    /// Gets the command to start a new round with the same setup as the finished one.
    /// </summary>
    public ICommand NewRoundCommand { get; }

    /// <summary>
    /// Gets the command to return to the main menu.
    /// </summary>
    public ICommand MainMenuCommand { get; }

    /// <summary>
    /// Formats a streak for display: "5-day streak", "1-day streak", or "No streak yet" for 0.
    /// </summary>
    /// <param name="days">The streak in days.</param>
    /// <returns>The display text.</returns>
    public static string FormatStreak(int days) => days > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{days}-day streak")
        : "No streak yet";

    /// <summary>
    /// Answers Escape as Back: to the Play hub, where the round was chosen. It never starts another round.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(PlayHubCommand);

    /// <summary>
    /// Loads the round results into the view model.
    /// </summary>
    /// <param name="round">The completed game round.</param>
    /// <param name="isNewHighScore">
    /// Whether the round's score was recorded as a new high score. Ignored for an unranked round, which never sets one.
    /// </param>
    /// <param name="daily">A completed Daily's record and streak; <see langword="null"/> for every other round.</param>
    /// <param name="firstInTable">
    /// Whether the round's score is now first in its high-score table, a big moment that opens the trophy stage.
    /// Ignored for an unranked round.
    /// </param>
    /// <param name="competition">The original ticket for an online round.</param>
    public void LoadResults(GameRound round, bool isNewHighScore = false, DailyCompletion? daily = null, bool firstInTable = false, RankedTicket? competition = null)
    {
        ArgumentNullException.ThrowIfNull(round);

        _roundSetup = round.Setup;
        _competition = competition;
        OnlineResult = string.Empty;
        _daily = round.Setup.Style == PlayStyle.Daily ? daily : null;

        // A Numbers or Cipher round's code keeps its variant: a Cipher code brings back the same key.
        _boardCode = round.BoardSeed is { } seed ? new BoardCode(round.Mode, seed, round.Setup.DisplayVariant) : null;
        CipherKey = round.Setup.IsCipher ? CipherKeyViewModel.ForResults(CipherBoard.Replay(round)) : null;

        // Like the share text, the results never give away a Daily's board as a code that someone could play before
        // their own Daily attempt. Practice replays today's Daily board, so it hides its code too.
        bool shareable = round.Setup.Style is not (PlayStyle.Daily or PlayStyle.Practice) && competition is null or { Style: "seeded" };
        _shownCode = shareable ? _boardCode : null;
        CopyStatusText = string.Empty;
        ShareStatusText = string.Empty;
        Score = round.Score;
        WordsFound = round.ValidWordCount;
        CompletionPercentage = round.CompletionPercentage;
        TotalPossibleWords = round.TotalPossibleWords;
        IsNewHighScore = isNewHighScore && round.Setup.IsRanked && competition is null;
        Trophy = TrophyMoment.ForRound(firstInTable && IsNewHighScore, _daily);
        ModeName = GameViewModel.GetModeDisplayName(round.Mode);
        HintsUsed = round.HintsUsed;

        var validWords = round.SubmittedWords.Where(w => w.Status == WordStatus.Valid).ToList();
        LongestWord = validWords.Count > 0
            ? validWords.OrderByDescending(w => w.Word.Length).First().Word
            : string.Empty;

        FoundWords.Clear();
        IEnumerable<WordResult> sortedFound = validWords
            .OrderByDescending(w => w.Word.Length)
            .ThenBy(w => w.Word, StringComparer.OrdinalIgnoreCase);
        foreach (WordResult word in sortedFound)
        {
            FoundWords.Add(word);
        }

        MissedWords.Clear();
        HashSet<string> foundWordSet = new(validWords.Select(w => w.Word), StringComparer.OrdinalIgnoreCase);
        if (round.AllPossibleWords != null)
        {
            IEnumerable<string> sortedMissed = round.AllPossibleWords
                .Where(w => !foundWordSet.Contains(w))
                .OrderByDescending(w => w.Length)
                .ThenBy(w => w, StringComparer.OrdinalIgnoreCase);
            foreach (string word in sortedMissed)
            {
                MissedWords.Add(word);
            }
        }

        MissedCount = MissedWords.Count;
        OnPropertyChanged(string.Empty);
        ((RelayCommand)EditRulesCommand).RaiseCanExecuteChanged();
        ((RelayCommand)NewRoundCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CopyBoardCodeCommand).RaiseCanExecuteChanged();
        ((RelayCommand)ShareCommand).RaiseCanExecuteChanged();
        ((RelayCommand)PracticeCommand).RaiseCanExecuteChanged();
    }

    /// <summary>Shows the confirmed receipt when the service has finished recording the result.</summary>
    /// <param name="receipt">The request that records and verifies the submitted score.</param>
    /// <returns>A task completing when the result is displayed.</returns>
    internal async Task ShowOnlineReceiptAsync(Task<string> receipt)
    {
        OnlineResult = "Checking the online score…";
        OnlineResult = await receipt.ConfigureAwait(true);
    }

    private async Task CopyBoardCodeAsync()
    {
        if (_shownCode is not { } code)
        {
            return;
        }

        CopyStatusText = await _clipboard.SetTextAsync(code.Text).ConfigureAwait(true) ? CodeCopiedText : CopyFailedText;
    }

    private async Task ShareAsync()
    {
        if (!HasShareText)
        {
            return;
        }

        ShareStatusText = await _clipboard.SetTextAsync(ShareText).ConfigureAwait(true) ? ShareCopiedText : CopyFailedText;
    }

    private async Task PracticeAsync()
    {
        if (!IsDaily || _boardCode is not { } code || _isStartingNewRound)
        {
            return;
        }

        _isStartingNewRound = true;
        try
        {
            // An unranked replay of the same board: it never touches the Daily records or the streak.
            await _session.SelectAsync(GameSetup.Practice(code.Board, code.Seed)).ConfigureAwait(true);
            _navigation.NavigateTo<GameViewModel>();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a Practice round");
            _isStartingNewRound = false;
        }
    }

    private async Task StartNewRoundAsync()
    {
        // A second click while the first is still starting the round must not start two rounds, and a Daily has one
        // attempt: it never starts again from here.
        if (_isStartingNewRound || IsDaily)
        {
            return;
        }

        _isStartingNewRound = true;
        try
        {
            // Replay the finished round's setup, whatever the session holds now. Without loaded results the
            // session's current setup is the one that was just played.
            if (_competition is { } ticket)
            {
                _navigation.NavigateTo<OnlineLobbyViewModel>();
                if (_navigation.CurrentViewModel is OnlineLobbyViewModel lobby)
                {
                    lobby.ReturnToCompetition(ticket.Style, ticket.Size, BoardCodeText);
                }

                return;
            }

            if (_roundSetup is not null)
            {
                await _session.SelectAsync(_roundSetup).ConfigureAwait(true);
            }

            _navigation.NavigateTo<GameViewModel>();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a new round");
            _isStartingNewRound = false;
        }
    }

    private void OnMainMenu()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }

    private void OnPlayHub()
    {
        _navigation.NavigateTo<PlayViewModel>();
    }

    private void OnEditRules()
    {
        if (IsCustom)
        {
            _navigation.NavigateTo<CustomSetupViewModel>();
        }
    }
}
