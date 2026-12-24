// <copyright file="TutorialViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Microsoft.Extensions.Logging;

/// <summary>
/// The tracing tutorial's steps, in order.
/// </summary>
public enum TutorialStep
{
    /// <summary>Trace the lit word and let go.</summary>
    Trace,

    /// <summary>Press Rotate.</summary>
    Rotate,

    /// <summary>Press Pause.</summary>
    Pause,

    /// <summary>Ready to play.</summary>
    Done,
}

/// <summary>
/// The tracing tutorial: a small untimed board with coach marks, shown on the first Play and replayable from How to Play
/// and Settings. The player traces the lit word C-A-T and lets go, presses Rotate, presses Pause, and is ready; it can
/// be skipped at any step. Finishing or skipping it remembers it, then plays the round chosen on the Play hub, or goes
/// back to where it was replayed from.
/// </summary>
public sealed class TutorialViewModel : ViewModelBase, IEscapeHandler
{
    /// <summary>The word the tutorial asks for.</summary>
    public const string Word = "CAT";

    private const int Size = 3;

    private static readonly string[] _letters = ["C", "A", "T", "O", "R", "S", "D", "E", "N"];

    private readonly INavigationService _navigation;
    private readonly IGameSession _session;
    private readonly IOnboarding _onboarding;
    private readonly ILogger<TutorialViewModel> _logger;
    private readonly List<TutorialTileViewModel> _trace = [];
    private TutorialStep _step = TutorialStep.Trace;
    private string _feedbackText = string.Empty;
    private bool _isLeaving;

    /// <summary>
    /// Initializes a new instance of the <see cref="TutorialViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="session">The game session, which starts the round the tutorial leads into.</param>
    /// <param name="onboarding">Remembers the tutorial and says where it leads.</param>
    /// <param name="logger">The logger.</param>
    public TutorialViewModel(INavigationService navigation, IGameSession session, IOnboarding onboarding, ILogger<TutorialViewModel> logger)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _onboarding = onboarding ?? throw new ArgumentNullException(nameof(onboarding));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Tiles = [.. _letters.Select((letter, index) => new TutorialTileViewModel(letter, index / Size, index % Size))];
        for (int i = 0; i < Word.Length; i++)
        {
            Tiles[i].IsLit = true;
        }

        RotateCommand = new RelayCommand(OnRotate);
        PauseCommand = new RelayCommand(OnPause, () => Step == TutorialStep.Pause);
        FinishCommand = new RelayCommand(() => _ = FinishAsync());
    }

    /// <summary>
    /// Gets the board's tiles, row by row.
    /// </summary>
    public ObservableCollection<TutorialTileViewModel> Tiles { get; }

    /// <summary>
    /// Gets the step the player is on.
    /// </summary>
    public TutorialStep Step
    {
        get
        {
            return _step;
        }

        private set
        {
            if (SetProperty(ref _step, value))
            {
                OnPropertyChanged(nameof(CoachText));
                OnPropertyChanged(nameof(IsRotateTarget));
                OnPropertyChanged(nameof(IsPauseTarget));
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(FinishText));
                ((RelayCommand)PauseCommand).RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>
    /// Gets the coach mark's words for the step.
    /// </summary>
    public string CoachText => Step switch
    {
        TutorialStep.Trace => "Drag from the C through the A to the T, then let go to play your word.",
        TutorialStep.Rotate => "Rotate turns the board a quarter turn. Every letter keeps its neighbors, so the words stay the same; a new angle helps you spot them. Press Rotate.",
        TutorialStep.Pause => "In a timed round, Pause stops the clock while you take a break. Press Pause.",
        _ => "That's all there is to it. Find as many words as you can!",
    };

    /// <summary>
    /// Gets what the last trace said: the word played, or how to try again.
    /// </summary>
    public string FeedbackText
    {
        get => _feedbackText;
        private set => SetProperty(ref _feedbackText, value);
    }

    /// <summary>
    /// Gets the word being traced.
    /// </summary>
    public string TracedWord => string.Concat(_trace.Select(tile => tile.Letter));

    /// <summary>
    /// Gets a value indicating whether Rotate is the button the coach mark points at.
    /// </summary>
    public bool IsRotateTarget => Step == TutorialStep.Rotate;

    /// <summary>
    /// Gets a value indicating whether Pause is the button the coach mark points at.
    /// </summary>
    public bool IsPauseTarget => Step == TutorialStep.Pause;

    /// <summary>
    /// Gets a value indicating whether the tutorial is over.
    /// </summary>
    public bool IsDone => Step == TutorialStep.Done;

    /// <summary>
    /// Gets the finish button's words: Play when the tutorial leads into a round, Done after a replay, and Skip before
    /// the end.
    /// </summary>
    public string FinishText
    {
        get
        {
            if (!IsDone)
            {
                return "Skip";
            }

            return _onboarding.PendingRound is null ? "Done" : "Play";
        }
    }

    /// <summary>
    /// Gets the command that turns the board a quarter turn clockwise.
    /// </summary>
    public ICommand RotateCommand { get; }

    /// <summary>
    /// Gets the command that shows what Pause does.
    /// </summary>
    public ICommand PauseCommand { get; }

    /// <summary>
    /// Gets the command that ends the tutorial (or skips it): it is remembered, and the chosen round starts.
    /// </summary>
    public ICommand FinishCommand { get; }

    /// <summary>
    /// Starts a trace on a tile.
    /// </summary>
    /// <param name="tile">The tile pressed.</param>
    public void BeginTrace(TutorialTileViewModel tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        CancelTrace();
        Add(tile);
    }

    /// <summary>
    /// Extends the trace to a tile that touches its last one and isn't in it yet.
    /// </summary>
    /// <param name="tile">The tile under the pointer.</param>
    public void ExtendTrace(TutorialTileViewModel tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        if (_trace.Count == 0 || _trace.Contains(tile))
        {
            return;
        }

        TutorialTileViewModel last = _trace[^1];
        if (Math.Abs(last.Row - tile.Row) <= 1 && Math.Abs(last.Column - tile.Column) <= 1)
        {
            Add(tile);
        }
    }

    /// <summary>Clears an interrupted trace and keeps the current lesson step.</summary>
    public void CancelTrace()
    {
        foreach (TutorialTileViewModel tile in _trace)
        {
            tile.IsSelected = false;
        }

        _trace.Clear();
        OnPropertyChanged(nameof(TracedWord));
    }

    /// <summary>
    /// Lets go of the trace: the lit word moves the tutorial on; anything else says how to try again.
    /// </summary>
    public void EndTrace()
    {
        string word = TracedWord;
        CancelTrace();
        if (word.Length == 0 || Step != TutorialStep.Trace)
        {
            return;
        }

        if (word == Word)
        {
            FeedbackText = "+1 pt! CAT is your first word.";
            foreach (TutorialTileViewModel tile in Tiles)
            {
                tile.IsLit = false;
            }

            Step = TutorialStep.Rotate;
        }
        else
        {
            FeedbackText = $"{word} isn't the lit word. Start on the C, drag through the A to the T, then let go.";
        }
    }

    /// <summary>
    /// Answers Escape as Skip.
    /// </summary>
    /// <returns><see langword="true"/>, the tutorial being left.</returns>
    public bool HandleEscape()
    {
        _ = FinishAsync();
        return true;
    }

    /// <summary>
    /// Ends the tutorial: remembers it, then starts the chosen round or goes back to where it was replayed from.
    /// </summary>
    /// <returns>A task.</returns>
    internal async Task FinishAsync()
    {
        if (_isLeaving)
        {
            return;
        }

        _isLeaving = true;
        await _onboarding.MarkTracingSeenAsync().ConfigureAwait(true);
        switch (_onboarding.ReturnTo)
        {
            case TutorialReturn.HowToPlay:
                _navigation.NavigateTo<HowToPlayViewModel>();
                return;
            case TutorialReturn.Settings:
                _navigation.NavigateTo<SettingsViewModel>();
                return;
        }

        if (_onboarding.PendingRound is not { } round)
        {
            _navigation.NavigateTo<PlayViewModel>();
            return;
        }

        try
        {
            await _session.SelectAsync(round).ConfigureAwait(true);
            _navigation.NavigateTo<GameViewModel>();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error starting a {Setup} round after the tutorial", round);
            _navigation.NavigateTo<PlayViewModel>();
        }
    }

    private void Add(TutorialTileViewModel tile)
    {
        tile.IsSelected = true;
        _trace.Add(tile);
        OnPropertyChanged(nameof(TracedWord));
    }

    // A quarter turn clockwise: the tile at (r, c) moves to (c, size - 1 - r); the letters stay upright.
    private void OnRotate()
    {
        string[] turned = new string[Tiles.Count];
        foreach (TutorialTileViewModel tile in Tiles)
        {
            turned[(tile.Column * Size) + (Size - 1 - tile.Row)] = tile.Letter;
        }

        for (int i = 0; i < Tiles.Count; i++)
        {
            Tiles[i].Letter = turned[i];
        }

        if (Step == TutorialStep.Rotate)
        {
            FeedbackText = "The board turned; its words are the same.";
            Step = TutorialStep.Pause;
        }
    }

    private void OnPause()
    {
        FeedbackText = "Paused: the clock stops until you resume.";
        Step = TutorialStep.Done;
    }
}
