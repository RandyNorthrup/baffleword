// <copyright file="MathGameViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Avalonia.Threading;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.Audio;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;

/// <summary>Local math setup, traced rounds, practice and Daily results.</summary>
public sealed class MathGameViewModel : ViewModelBase, IEscapeHandler, IPausesWhenInactive, IDisposable, IFlushesOnExit
{
    private readonly INavigationService _navigation;
    private readonly MathBoardFactory _factory;
    private readonly MathHistory _history;
    private readonly TimeProvider _clock;
    private readonly IClipboardService _clipboard;
    private readonly ISoundEffectPlayer _sound;
    private readonly ILookService _looks;
    private readonly MathAwards _awards;
    private readonly Core.Arcade.IPlayerJournalStore? _playerJournal;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly List<MathTileViewModel> _path = [];
    private MathRound? _round;
    private MathBoardCode? _code;
    private string _style = "Casual";
    private string _state = "Setup";
    private int _choice;
    private int _styleIndex;
    private int _sizeIndex;
    private int _difficultyIndex = 1;
    private int _timerIndex = 1;
    private Guid _id;
    private DateOnly _date;
    private DateOnly? _dailyInfoDate;
    private long _started;
    private TimeSpan? _remaining;
    private string _feedback = string.Empty;
    private bool _busy;
    private bool _inactive;
    private bool _disposed;
    private bool _saved;
    private Task _resultWrite = Task.CompletedTask;
    private Task _dealWork = Task.CompletedTask;
    private bool _closing;
    private int _streak;
    private bool _dailyPlayed;

    /// <summary>Initializes a new instance of the <see cref="MathGameViewModel"/> class.</summary>
    /// <param name="navigation">Screen navigation.</param>
    /// <param name="factory">Seeded math dealer.</param>
    /// <param name="history">Local scores and daily reservations.</param>
    /// <param name="clock">Timestamp and daily clock.</param>
    /// <param name="clipboard">Result sharing.</param>
    /// <param name="sound">Board audio.</param>
    /// <param name="looks">Selected scapes.</param>
    /// <param name="awards">Math achievement progress and celebrations.</param>
    /// <param name="playerJournal">Local player experience and daily quests.</param>
    public MathGameViewModel(INavigationService navigation, MathBoardFactory factory, MathHistory history, TimeProvider clock, IClipboardService clipboard, ISoundEffectPlayer sound, ILookService looks, MathAwards awards, Core.Arcade.IPlayerJournalStore? playerJournal = null)
    {
        _navigation = navigation;
        _factory = factory;
        _history = history;
        _clock = clock;
        _clipboard = clipboard;
        _sound = sound;
        _looks = looks;
        _awards = awards;
        _playerJournal = playerJournal;
        StartCommand = new RelayCommand(() => _ = StartAsync(false, false));
        DailyCommand = new RelayCommand(() => _ = StartAsync(true, false));
        ReplayCommand = new RelayCommand(() => _ = StartAsync(false, true));
        PauseCommand = new RelayCommand(Pause);
        ResumeCommand = new RelayCommand(Resume);
        FinishCommand = new RelayCommand(() => _ = FinishAsync());
        HintCommand = new RelayCommand(ShowHint);
        BackCommand = new RelayCommand(() => _navigation.NavigateTo<PlayViewModel>());
        SetupCommand = new RelayCommand(Reset);
        ShareCommand = new RelayCommand(() => _ = ShareAsync());
        RecordsCommand = new RelayCommand(() => MathRecordsViewModel.Open(_navigation, Choice, SizeIndex));
        RetryCommand = new RelayCommand(() => _ = SaveAsync());
        _timer.Tick += OnTick;
        _ = RefreshDailyAsync();
    }

    /// <summary>Gets the games and learning presets.</summary>
    public static IReadOnlyList<string> Choices { get; } = ["Sum Hunt", "Equation Path", "Make the Target", "Word Sums", "Kids", "Make 10", "Add to 20", "Times Tables"];

    /// <summary>Gets the play styles.</summary>
    public static IReadOnlyList<string> Styles { get; } = ["Casual", "Tournament", "Custom"];

    /// <summary>Gets the board sizes.</summary>
    public static IReadOnlyList<string> Sizes { get; } = ["4 × 4", "5 × 5", "6 × 6"];

    /// <summary>Gets the difficulty levels.</summary>
    public static IReadOnlyList<string> Levels { get; } = ["Easy", "Medium", "Hard"];

    /// <summary>Gets the custom clock choices.</summary>
    public static IReadOnlyList<string> Timers { get; } = ["Untimed", "3 minutes", "5 minutes", "10 minutes"];

    /// <summary>Gets or sets the selected puzzle.</summary>
    public int Choice { get => _choice; set => ChangeChoice(ref _choice, value, Choices.Count); }

    /// <summary>Gets or sets the selected style.</summary>
    public int StyleIndex { get => _styleIndex; set => ChangeChoice(ref _styleIndex, value, Styles.Count); }

    /// <summary>Gets or sets the selected size.</summary>
    public int SizeIndex { get => _sizeIndex; set => ChangeChoice(ref _sizeIndex, value, Sizes.Count); }

    /// <summary>Gets or sets the selected difficulty.</summary>
    public int DifficultyIndex { get => _difficultyIndex; set => ChangeChoice(ref _difficultyIndex, value, Levels.Count); }

    /// <summary>Gets or sets the custom timer.</summary>
    public int TimerIndex { get => _timerIndex; set => ChangeChoice(ref _timerIndex, value, Timers.Count); }

    /// <summary>Gets or sets the board code a player wants to replay.</summary>
    public string CodeInput { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether the setup is visible.</summary>
    public bool IsSetup => _state == "Setup";

    /// <summary>Gets a value indicating whether the board is playable.</summary>
    public bool Playing => _state == "Playing";

    /// <summary>Gets a value indicating whether the board is paused.</summary>
    public bool Paused => _state == "Paused";

    /// <summary>Gets a value indicating whether results are showing.</summary>
    public bool Results => _state == "Results";

    /// <summary>Gets a value indicating whether controls accept input.</summary>
    public bool Ready => !_busy;

    /// <summary>Gets a value indicating whether normal settings are relevant.</summary>
    public bool StandardRules => Choice < 4;

    /// <summary>Gets a value indicating whether the difficulty is editable.</summary>
    public bool CanSetDifficulty => StandardRules && StyleIndex != 1;

    /// <summary>Gets a value indicating whether the timer can be changed.</summary>
    public bool CanSetTimer => StandardRules && StyleIndex == 2;

    /// <summary>Gets a value indicating whether this board allows hints.</summary>
    public bool CanHint => _style is not ("Daily" or "Tournament");

    /// <summary>Gets a value indicating whether replication controls are appropriate.</summary>
    public bool CanShare => Results && _code?.Practice == MathPractice.None;

    /// <summary>Gets a value indicating whether a save needs retrying.</summary>
    public bool SaveFailed => Results && !_saved && !_busy;

    /// <summary>Gets the selected or active mode title.</summary>
    public string Title => _state switch { "Setup" => "Math", _ when _style == "Daily" => "Daily Math", _ => Choices[ActiveChoice] };

    /// <summary>Gets the board width.</summary>
    public int Columns => _code?.Size ?? 4;

    /// <summary>Gets the round rules in player language.</summary>
    public string Rules => Instructions(ActiveChoice);

    /// <summary>Gets settings that apply to the selected start.</summary>
    public string SetupNote => !StandardRules
        ? "Easy · 4 × 4 · Untimed · Hints on"
        : StyleIndex switch
        {
            1 => $"Medium · {OfficialMinutes(SizeIndex + 4)} minutes · Ranked locally",
            2 => "Your rules · Hints on · Unranked",
            _ => "Untimed · Hints on · Unranked",
        };

    /// <summary>Gets the conditions for today's ranked or practice start.</summary>
    public string DailyDescription => _dailyPlayed ? "You’ve used today’s ranked attempt. Practice the same target at your own pace." : "Find as many exact expressions as you can in three minutes. Your first start today counts.";

    /// <summary>Gets today's action label.</summary>
    public string DailyAction => _dailyPlayed ? "Practice Today’s Puzzle" : "Play Today’s Puzzle";

    /// <summary>Gets the active streak, if any.</summary>
    public string DailyStreak => _streak > 0 ? $"{_streak}-day Math streak" : string.Empty;

    /// <summary>Gets the scoreboard.</summary>
    public string Score => (_round?.Score ?? 0).ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>Gets the score with its unit, for the results.</summary>
    public string ScoreText => OnlineProtocol.Points(_round?.Score ?? 0);

    /// <summary>Gets the board-side reminder of the objective.</summary>
    public string RoundTip => ActiveChoice switch
    {
        1 => "Balance both sides of =.",
        2 => "Make the target in up to seven tiles.",
        3 => "Double a word by matching its letter sum.",
        5 => "Find six different ways to make 10.",
        7 => "Trace two factors and a ×.",
        _ => "Add touching tiles to reach a target.",
    };

    /// <summary>Gets the goal progress.</summary>
    public string Progress => _round switch
    {
        null => string.Empty,
        { Practice: not MathPractice.None, Complete: false } => $"{_round.Goal - _round.Progress} more to find!",
        _ => $"{_round.Progress} of {_round.Goal} found",
    };

    /// <summary>Gets the objective heading.</summary>
    public string GoalTitle => _round?.Mode switch { MathPuzzleMode.EquationPath => "Equations", MathPuzzleMode.MakeTheTarget => "Make This Number", _ => "Target Sums" };

    /// <summary>Gets the ordered path used by the board trail.</summary>
    public IReadOnlyList<MathTileViewModel> Path => _path;

    /// <summary>Gets each target as a separately marked chip.</summary>
    public IReadOnlyList<string> TargetLabels { get; private set; } = [];

    /// <summary>Gets the live trace and its value.</summary>
    public string Trace
    {
        get
        {
            string text = string.Concat(_path.Select(t => t.Cell.Letter));
            if (text.Length == 0 || _round is null)
            {
                return string.Empty;
            }

            return _round.Mode switch
            {
                MathPuzzleMode.SumHunt => $"{string.Join(" + ", _path.Select(t => t.Cell.Letter))} = {text.Sum(c => c - '0')}",
                MathPuzzleMode.WordSums => $"{text} = {text.Sum(c => c - 'A' + 1)}",
                MathPuzzleMode.MakeTheTarget when MathExpression.TryEvaluate(text, _code!.Practice == MathPractice.TimesTables ? MathDifficulty.Medium : _code.Difficulty, out int value) => $"{text} = {value}",
                _ => text,
            };
        }
    }

    /// <summary>Gets the most recent action feedback.</summary>
    public string Feedback
    {
        get
        {
            return _feedback;
        }

        private set
        {
            if (SetProperty(ref _feedback, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    /// <summary>Gets the clock label.</summary>
    public string ClockText => _remaining.HasValue ? TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(TimeLeft.TotalSeconds))).ToString(@"m\:ss", CultureInfo.InvariantCulture) : "Untimed";

    /// <summary>Gets the single current message shown below the board.</summary>
    public string StatusText => _path.Count > 0 ? Trace : Feedback;

    /// <summary>Gets the board rules and style.</summary>
    public string BoardLabel => _code is null ? string.Empty : $"{_style} · {Columns}\u00A0×\u00A0{Columns} · {_code.Difficulty}";

    /// <summary>Gets the round's finished heading.</summary>
    public string ResultTitle => _round?.Complete == true ? "Board Cleared!" : "Round Complete!";

    /// <summary>Gets the board code.</summary>
    public string BoardCode => _code?.ToString() ?? string.Empty;

    /// <summary>Gets the tiles in reading order.</summary>
    public IReadOnlyList<MathTileViewModel> Tiles { get; private set; } = [];

    /// <summary>Gets scoring finds, most recent first.</summary>
    public ObservableCollection<string> Finds { get; } = [];

    /// <summary>Gets the command that starts the chosen game.</summary>
    public ICommand StartCommand { get; }

    /// <summary>Gets the command that starts today’s puzzle.</summary>
    public ICommand DailyCommand { get; }

    /// <summary>Gets the command that plays a shared code unranked.</summary>
    public ICommand ReplayCommand { get; }

    /// <summary>Gets the command that pauses play.</summary>
    public ICommand PauseCommand { get; }

    /// <summary>Gets the command that resumes play.</summary>
    public ICommand ResumeCommand { get; }

    /// <summary>Gets the command that finishes and saves the round.</summary>
    public ICommand FinishCommand { get; }

    /// <summary>Gets the command that lights a starting tile.</summary>
    public ICommand HintCommand { get; }

    /// <summary>Gets the command that returns to Play.</summary>
    public ICommand BackCommand { get; }

    /// <summary>Gets the command that returns to math setup.</summary>
    public ICommand SetupCommand { get; }

    /// <summary>Gets the command that copies the result and code.</summary>
    public ICommand ShareCommand { get; }

    /// <summary>Gets the command that reads local records.</summary>
    public ICommand RecordsCommand { get; }

    /// <summary>Gets the command that retries saving this result.</summary>
    public ICommand RetryCommand { get; }

    private int ActiveChoice => _code switch { null => Choice, { Practice: MathPractice.None } => (int)_code.Mode, _ => 3 + (int)_code.Practice };

    private TimeSpan TimeLeft => _remaining.GetValueOrDefault() - (Playing ? _clock.GetElapsedTime(_started) : TimeSpan.Zero);

    /// <summary>Starts a new board, or a replay of a shared board.</summary>
    /// <param name="daily">Use today's ranked puzzle.</param>
    /// <param name="replay">Decode the entered board.</param>
    /// <returns>The deal and reservation operation.</returns>
    public Task StartAsync(bool daily, bool replay)
    {
        if (_dealWork.IsCompleted && !_closing)
        {
            _dealWork = DealAsync(daily, replay);
        }

        return _dealWork;
    }

    /// <summary>Adds a touching tile, or undoes the last step on a backtrack.</summary>
    /// <param name="tile">Tile under the pointer or keyboard cursor.</param>
    public void Extend(MathTileViewModel tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        if (!Playing || tile.Cell.IsBlocked || !Tiles.Contains(tile))
        {
            return;
        }

        if (_path.Count > 1 && tile == _path[^2])
        {
            _path[^1].Step = 0;
            _path.RemoveAt(_path.Count - 1);
        }
        else if (!tile.Selected && (_path.Count == 0 || tile.Cell.IsAdjacentTo(_path[^1].Cell)))
        {
            _path.Add(tile);
            tile.Step = _path.Count;
            _sound.Play(SoundEffect.TileClick);
        }

        OnPropertyChanged(nameof(Trace));
        OnPropertyChanged(nameof(StatusText));
    }

    /// <summary>Clears the trace without scoring.</summary>
    public void CancelTrace()
    {
        foreach (MathTileViewModel tile in _path)
        {
            tile.Step = 0;
        }

        _path.Clear();
        OnPropertyChanged(nameof(Trace));
        OnPropertyChanged(nameof(StatusText));
    }

    /// <summary>Scores the current trace once and advances progress.</summary>
    public void Submit()
    {
        if (!Playing || _round is null || _path.Count == 0)
        {
            return;
        }

        if (_remaining.HasValue && TimeLeft <= TimeSpan.Zero)
        {
            _ = FinishAsync();
            return;
        }

        int before = _round.Score;
        int progress = _round.Progress;
        BoardCell[] cells = [.. _path.Select(t => t.Cell)];
        Feedback = _round.Submit(cells);
        if (_round.Progress > progress)
        {
            _awards.Record(_round, cells, _style == "Daily");
        }

        CancelTrace();
        if (_round.Score > before)
        {
            Finds.Insert(0, Feedback);
            Feedback = string.Empty;
            foreach (MathTileViewModel tile in Tiles.Where(t => t.Hint))
            {
                tile.Hint = false;
            }

            _sound.Play(_round.Complete ? SoundEffect.BoardCleared : SoundEffect.WordValid);
        }
        else if (_code!.Practice == MathPractice.None)
        {
            _sound.Play(SoundEffect.WordInvalid);
        }

        Notify();
        if (_round.Complete)
        {
            _ = FinishAsync();
        }
    }

    /// <inheritdoc/>
    public bool HandleEscape()
    {
        if (_busy)
        {
            return true;
        }

        if (Playing)
        {
            Pause();
        }
        else if (Paused)
        {
            Resume();
        }
        else if (Results)
        {
            Reset();
        }
        else
        {
            BackCommand.Execute(null);
        }

        return true;
    }

    /// <inheritdoc/>
    public bool PauseWhenInactive()
    {
        _inactive = true;
        if (!Playing || !_remaining.HasValue)
        {
            return false;
        }

        Pause();
        return true;
    }

    /// <inheritdoc/>
    public void WindowActivated()
    {
        _inactive = false;
        if (IsSetup && !_busy && _dailyInfoDate != DateOnly.FromDateTime(_clock.GetLocalNow().DateTime))
        {
            _ = RefreshDailyAsync();
        }
    }

    /// <inheritdoc/>
    public Task FlushForExitAsync()
    {
        _closing = true;
        _timer.Stop();
        return Task.WhenAll(_dealWork, _resultWrite);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    private static int OfficialMinutes(int size) => GameModeConfig.ForMode(size switch { 4 => GameMode.Standard, 5 => GameMode.BigBoard, _ => GameMode.SuperBoard }).DefaultTimerSeconds / 60;

    private static string Instructions(int index) => index switch
    {
        1 => "Trace a true equation with one equals sign. Use up to seven tiles. Multiply and divide before adding or subtracting.",
        2 => "Trace up to seven tiles to make the target. Each different exact expression counts. Within five earns one point.",
        3 => "Trace words on touching letters. Hit a target letter sum for double points. Every new word scores.",
        5 => "Find six different ways to make 10. Drag through touching numbers and add them together.",
        6 => "Add touching numbers to reach each target, up to 20. Take as long as you like.",
        7 => "Connect a number, a times sign and another number. Find the products of the 2 to 10 times tables.",
        4 => "Drag through two or more touching numbers. Add them up to find a target. A hint will help you start.",
        _ => "Add two or more touching numbers to reach each target. Longer paths score more. Use each tile once.",
    };

    private void ChangeChoice(ref int field, int value, int count)
    {
        if (value >= 0 && value < count && field != value && !_busy)
        {
            field = value;
            Notify();
        }
    }

    private void ShowHint()
    {
        if (Playing && CanHint && _round?.Hint() is { } cell)
        {
            MathTileViewModel tile = Tiles.Single(t => t.Cell == cell);
            tile.Hint = true;
            Feedback = $"Start from {tile.Cell.Letter} in row {cell.Row + 1}, column {cell.Column + 1}.";
        }
    }

    private void Pause()
    {
        if (Playing)
        {
            _remaining = _remaining.HasValue ? TimeLeft : null;
            _state = "Paused";
            _timer.Stop();
            CancelTrace();
            Notify();
        }
    }

    private void Resume()
    {
        if (Paused)
        {
            _state = "Playing";
            StartClock();
            Notify();
        }
    }

    private void StartClock()
    {
        _started = _clock.GetTimestamp();
        if (Playing && _remaining.HasValue)
        {
            _timer.Start();
        }
    }

    private void OnTick(object? sender, EventArgs args)
    {
        OnPropertyChanged(nameof(ClockText));
        if (Playing && TimeLeft <= TimeSpan.Zero)
        {
            _ = FinishAsync();
        }
    }

    private async Task DealAsync(bool daily, bool replay)
    {
        if (!IsSetup || _busy || _disposed)
        {
            return;
        }

        MathBoardCode code;
        _date = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        if (daily && _dailyPlayed && _dailyInfoDate != _date)
        {
            // The player selected Practice on yesterday's screen. A new ranked attempt needs its own Start.
            await RefreshDailyAsync().ConfigureAwait(true);
            if (_dailyInfoDate == _date && !_dailyPlayed && IsSetup)
            {
                Feedback = "A new Daily Math puzzle is ready.";
            }

            return;
        }

        if (replay)
        {
            if (!MathBoardCode.TryParse(CodeInput, out MathBoardCode? parsed))
            {
                Feedback = "Check the Math board code and try again.";
                return;
            }

            code = parsed;
        }
        else
        {
            MathPractice practice = daily || StandardRules ? MathPractice.None : (MathPractice)(Choice - 3);
            MathPuzzleMode mode = practice switch
            {
                _ when daily => MathPuzzleMode.MakeTheTarget,
                MathPractice.TimesTables => MathPuzzleMode.MakeTheTarget,
                MathPractice.None => (MathPuzzleMode)Choice,
                _ => MathPuzzleMode.SumHunt,
            };
            MathDifficulty difficulty = practice switch
            {
                _ when daily => MathDifficulty.Medium,
                MathPractice.None when StyleIndex == 1 => MathDifficulty.Medium,
                MathPractice.None => (MathDifficulty)DifficultyIndex,
                _ => MathDifficulty.Easy,
            };
            int size = daily || practice != MathPractice.None ? 4 : SizeIndex + 4;
            BoardSeed seed = daily ? DailySeed.For(_date, GameMode.Standard) : BoardSeed.CreateRandom();
            code = new MathBoardCode(mode, size, difficulty, practice, seed);
        }

        _busy = true;
        Notify();
        Feedback = "Dealing your board…";
        try
        {
            MathRound round = await Task.Run(() => _factory.Create(code.Mode, code.Size, code.Difficulty, code.Seed, code.Practice)).ConfigureAwait(true);
            if (_disposed || _closing)
            {
                return;
            }

            _id = Guid.NewGuid();
            _style = code.Practice switch { _ when daily => "Daily", _ when replay => "Replay", MathPractice.None => Styles[StyleIndex], _ => "Practice" };
            if (daily && !await _history.ReserveDailyAsync(_id, _date, code).ConfigureAwait(true))
            {
                _style = "Daily practice";
            }

            if (_disposed || _closing)
            {
                return;
            }

            _remaining = _style switch
            {
                "Daily" => TimeSpan.FromMinutes(3),
                "Tournament" => TimeSpan.FromMinutes(OfficialMinutes(code.Size)),
                "Custom" when TimerIndex > 0 => TimeSpan.FromMinutes(TimerIndex switch { 1 => 3, 2 => 5, _ => 10 }),
                _ => null,
            };
            _round = round;
            _code = code;
            _saved = false;
            if (daily)
            {
                _dailyPlayed = true;
            }

            Finds.Clear();
            Tiles = [.. round.Board.AllCells.Select(cell => new MathTileViewModel(cell, code.Mode == MathPuzzleMode.WordSums))];
            Feedback = _style == "Daily practice" ? "Today's ranked attempt was used. Enjoy a practice round." : string.Empty;
            _looks.Show(LookContext.Round(_style switch { "Daily" or "Daily practice" => PlayStyle.Daily, "Tournament" => PlayStyle.Tournament, _ => PlayStyle.Casual }));
            _state = _inactive && _remaining.HasValue ? "Paused" : "Playing";
            StartClock();
        }
        catch (Exception error) when (error is SqliteException or InvalidOperationException or IOException)
        {
            Feedback = "This board couldn’t start. Try again.";
        }
        finally
        {
            _busy = false;
            Notify();
        }
    }

    private async Task FinishAsync()
    {
        if ((!Playing && !Paused) || _busy)
        {
            return;
        }

        _timer.Stop();
        CancelTrace();
        _state = "Results";
        Feedback = string.Empty;
        await SaveAsync().ConfigureAwait(true);
    }

    private Task SaveAsync()
    {
        if (_resultWrite.IsCompleted)
        {
            _resultWrite = WriteResultAsync();
        }

        return _resultWrite;
    }

    private async Task WriteResultAsync()
    {
        if (!Results || _busy || _round is null || _code is null)
        {
            return;
        }

        _busy = true;
        Notify();
        try
        {
            await _history.FinishAsync(_id, _code, _style, _round, _date).ConfigureAwait(true);
            if (_playerJournal is not null)
            {
                await _playerJournal.RecordAsync(new Core.Arcade.PlayerActivity($"math-{_id:N}", _date, _round.ScoringFinds, _round.Score, _round.LongFinds, Cleared: _round.Complete)).ConfigureAwait(true);
            }

            if (_style == "Daily")
            {
                _streak = await _history.StreakAsync(_date).ConfigureAwait(true);
                _awards.DailyStreak(_streak);
                Feedback = _round.Progress > 0 ? $"{_streak}-day Daily Math streak" : "Find an exact expression to earn a Daily Math streak day.";
            }

            _saved = true;
        }
        catch (SqliteException)
        {
            Feedback = "Your result couldn’t be saved. Retry to keep this round.";
        }
        finally
        {
            _busy = false;
            Notify();
        }
    }

    private async Task RefreshDailyAsync()
    {
        DateOnly today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        try
        {
            bool played = await _history.DailyPlayedAsync(today).ConfigureAwait(true);
            int streak = await _history.StreakAsync(today).ConfigureAwait(true);
            if (IsSetup && !_disposed && today == DateOnly.FromDateTime(_clock.GetLocalNow().DateTime))
            {
                _dailyInfoDate = today;
                _dailyPlayed = played;
                _streak = streak;
                OnPropertyChanged(nameof(DailyDescription));
                OnPropertyChanged(nameof(DailyAction));
                OnPropertyChanged(nameof(DailyStreak));
            }
        }
        catch (SqliteException)
        {
            Feedback = "Today’s Math record couldn’t be read.";
        }
    }

    private async Task ShareAsync()
    {
        if (CanShare && _round is not null)
        {
            string text = _style == "Daily"
                ? $"Daily Math {_date:yyyy-MM-dd} · {_round.Progress} ways to make {_round.Targets[0]} · {_streak}-day streak\n{BoardCode}"
                : $"{Title} · {ScoreText} · {Progress}\n{BoardCode}";
            Feedback = await _clipboard.SetTextAsync(text).ConfigureAwait(true) ? "Result and board code copied." : "Copy failed. The board code is shown below.";
        }
    }

    private void Reset()
    {
        if (_busy)
        {
            return;
        }

        _state = "Setup";
        _round = null;
        _code = null;
        _looks.Show(LookContext.Menus);
        Feedback = string.Empty;
        Notify();
        _ = RefreshDailyAsync();
    }

    private void Notify()
    {
        TargetLabels = _round is null ? [] : [.. _round.Targets.Select(t => _round.HasMatched(t) ? $"✓ {t}" : t.ToString(CultureInfo.CurrentCulture))];
        OnPropertyChanged(string.Empty);
    }
}
