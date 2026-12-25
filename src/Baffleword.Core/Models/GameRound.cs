// <copyright file="GameRound.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

using Baffleword.Core.Setup;

/// <summary>
/// Represents the state of a single Baffleword game round.
/// </summary>
public sealed class GameRound
{
    private readonly List<WordResult> _submittedWords = [];
    private readonly TimeProvider _timeProvider;
    private GameRoundState _state;
    private bool _isClockRunning;
    private long _playSegmentStartTimestamp;
    private TimeSpan _completedPlayTime;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameRound"/> class for a setup.
    /// </summary>
    /// <param name="board">The game board for this round, generated for <paramref name="setup"/>.</param>
    /// <param name="setup">The setup the round is played with, timed or untimed.</param>
    /// <param name="timeProvider">The clock used to measure active play time; defaults to <see cref="TimeProvider.System"/>.</param>
    public GameRound(GameBoard board, GameSetup setup, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(setup);

        _timeProvider = timeProvider ?? TimeProvider.System;
        Board = board;
        Setup = setup;
        TimerDuration = setup.TimerDuration;
        DateTimeOffset now = _timeProvider.GetUtcNow();
        StartedAt = now.UtcDateTime;
        StartedAtLocal = TimeZoneInfo.ConvertTime(now, _timeProvider.LocalTimeZone);
        BoardSeed = setup.BoardSeed;
        State = GameRoundState.Playing;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GameRound"/> class from rules alone. The round's
    /// <see cref="Setup"/> is <see cref="GameSetup.ForRules"/>: Tournament for the board's official rules, otherwise
    /// Custom.
    /// </summary>
    /// <param name="board">The game board for this round.</param>
    /// <param name="timerDuration">The total timer duration; must be longer than zero.</param>
    /// <param name="minimumWordLength">The minimum word length required; at least 3.</param>
    /// <param name="mode">The game mode for this round.</param>
    /// <param name="timeProvider">The clock used to measure active play time; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The timer or the minimum word length is out of range.</exception>
    public GameRound(
        GameBoard board,
        TimeSpan timerDuration,
        int minimumWordLength,
        GameMode mode = GameMode.Standard,
        TimeProvider? timeProvider = null)
        : this(board, GameSetup.ForRules(mode, timerDuration, minimumWordLength), timeProvider)
    {
    }

    /// <summary>
    /// Gets the game board for this round.
    /// </summary>
    public GameBoard Board { get; }

    /// <summary>
    /// Gets the setup this round is played with: board, play style, variants, seed, timer and minimum word length.
    /// </summary>
    public GameSetup Setup { get; }

    /// <summary>
    /// Gets the game mode (board) for this round.
    /// </summary>
    public GameMode Mode => Setup.Board;

    /// <summary>
    /// Gets the timer duration, or <see langword="null"/> for an untimed round.
    /// </summary>
    public TimeSpan? TimerDuration { get; }

    /// <summary>
    /// Gets a value indicating whether the round has a timer. An untimed round only ends when the player finishes it.
    /// </summary>
    public bool IsTimed => TimerDuration is not null;

    /// <summary>
    /// Gets the minimum word length.
    /// </summary>
    public int MinimumWordLength => Setup.MinimumWordLength;

    /// <summary>Gets the unique session id used for idempotent local rewards.</summary>
    public Guid JournalId { get; } = Guid.NewGuid();

    /// <summary>
    /// Gets the UTC time the round started.
    /// </summary>
    public DateTime StartedAt { get; }

    /// <summary>
    /// Gets the moment the round started on the player's local clock (the round clock's
    /// <see cref="TimeProvider.LocalTimeZone"/>), with its offset from UTC.
    /// </summary>
    public DateTimeOffset StartedAtLocal { get; }

    /// <summary>
    /// Gets the seed of the board this round is played on, from which <see cref="Random.BoardCode"/> shares it: the
    /// setup's seed for a seeded, Daily or Practice round, or the fresh seed the game engine drew for a random board.
    /// <see langword="null"/> only when the round was given a board that no seed describes.
    /// </summary>
    public Random.BoardSeed? BoardSeed { get; init; }

    /// <summary>
    /// Gets or sets the current state of the round.
    /// </summary>
    /// <remarks>
    /// Entering <see cref="GameRoundState.Playing"/> starts a play segment on the monotonic clock;
    /// leaving it adds the segment to <see cref="ElapsedPlayTime"/>. Paused and ended time is not counted.
    /// </remarks>
    public GameRoundState State
    {
        get
        {
            return _state;
        }

        set
        {
            bool shouldRun = value == GameRoundState.Playing;
            if (_isClockRunning && !shouldRun)
            {
                _completedPlayTime += _timeProvider.GetElapsedTime(_playSegmentStartTimestamp);
                _isClockRunning = false;
            }
            else if (!_isClockRunning && shouldRun)
            {
                _playSegmentStartTimestamp = _timeProvider.GetTimestamp();
                _isClockRunning = true;
            }

            _state = value;
        }
    }

    /// <summary>
    /// Gets the active play time so far, excluding paused time. A timed round caps it at <see cref="TimerDuration"/>;
    /// an untimed round counts on for as long as it is played.
    /// </summary>
    public TimeSpan ElapsedPlayTime
    {
        get
        {
            TimeSpan elapsed = _completedPlayTime;
            if (_isClockRunning)
            {
                elapsed += _timeProvider.GetElapsedTime(_playSegmentStartTimestamp);
            }

            // A setup's timer is always longer than zero, so it caps the play time directly.
            return TimerDuration is { } timer && elapsed >= timer ? timer : elapsed;
        }
    }

    /// <summary>
    /// Gets the play time left on the round timer, never negative; <see langword="null"/> for an untimed round, which
    /// never runs out of time.
    /// </summary>
    public TimeSpan? TimeRemaining
    {
        get
        {
            if (TimerDuration is not { } timer)
            {
                return null;
            }

            TimeSpan remaining = timer - ElapsedPlayTime;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets a value indicating whether a timed round's timer has run out. Always <see langword="false"/> for an untimed
    /// round.
    /// </summary>
    public bool IsOutOfTime => TimeRemaining is { } remaining && remaining <= TimeSpan.Zero;

    /// <summary>
    /// Gets the number of hints the player has asked for this round.
    /// </summary>
    public int HintsUsed { get; private set; }

    /// <summary>
    /// Gets the number of times the player has rotated the board this round.
    /// </summary>
    public int Rotations { get; private set; }

    /// <summary>
    /// Gets the list of submitted word results.
    /// </summary>
    public IReadOnlyList<WordResult> SubmittedWords => _submittedWords;

    /// <summary>
    /// Gets the current score for this round.
    /// </summary>
    public int Score => _submittedWords.Where(w => w.Status == WordStatus.Valid).Sum(w => w.Points);

    /// <summary>
    /// Gets the number of valid words found.
    /// </summary>
    public int ValidWordCount => _submittedWords.Count(w => w.Status == WordStatus.Valid);

    /// <summary>
    /// Gets the number of invalid submissions.
    /// </summary>
    public int InvalidSubmissionCount => _submittedWords.Count(w => w.Status != WordStatus.Valid);

    /// <summary>
    /// Gets or sets the total possible words on this board (set after solving).
    /// </summary>
    public int TotalPossibleWords { get; set; }

    /// <summary>
    /// Gets or sets all possible words on this board (set after solving).
    /// </summary>
    public IReadOnlyList<string>? AllPossibleWords { get; set; }

    /// <summary>
    /// Gets the completion percentage (valid words found / total possible).
    /// </summary>
    public double CompletionPercentage =>
        TotalPossibleWords > 0 ? (double)ValidWordCount / TotalPossibleWords * 100.0 : 0.0;

    /// <summary>
    /// Adds a word result to this round.
    /// </summary>
    /// <param name="result">The word result to add.</param>
    public void AddWordResult(WordResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        _submittedWords.Add(result);
    }

    /// <summary>
    /// Counts one hint. Only a round whose setup allows hints, and that is being played, can use one.
    /// </summary>
    /// <exception cref="InvalidOperationException">The setup does not allow hints, or the round is not being played.</exception>
    public void RecordHint()
    {
        if (!Setup.HintsEnabled)
        {
            throw new InvalidOperationException($"Hints are not allowed in this {Setup.PlayStyleKey} round.");
        }

        EnsurePlaying("use a hint");
        HintsUsed++;
    }

    /// <summary>
    /// Counts one quarter turn of the board. Rotating only changes how the board is shown, never which letters are
    /// adjacent, so every play style allows it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The round is not being played.</exception>
    public void RecordRotation()
    {
        EnsurePlaying("rotate the board");
        Rotations++;
    }

    /// <summary>
    /// Checks whether a word has already been submitted (case-insensitive).
    /// </summary>
    /// <param name="word">The word to check.</param>
    /// <returns><see langword="true"/> if the word was already submitted; otherwise, <see langword="false"/>.</returns>
    public bool HasBeenSubmitted(string word)
    {
        return _submittedWords.Any(w =>
            w.Status == WordStatus.Valid &&
            string.Equals(w.Word, word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Counts the words of each length still to be found on the board. The board's words must be known
    /// (<see cref="AllPossibleWords"/>); Casual and hinted rounds solve the board when they start.
    /// </summary>
    /// <returns>One group per word length on the board, shortest first; empty while the board is unsolved.</returns>
    public IReadOnlyList<WordLengthGroup> RemainingWordsByLength() =>
        AllPossibleWords is { } words
            ? RemainingWords.ByLength(words, _submittedWords.Where(w => w.Status == WordStatus.Valid).Select(w => w.Word))
            : [];

    private void EnsurePlaying(string action)
    {
        if (State != GameRoundState.Playing)
        {
            throw new InvalidOperationException($"Only a round being played can {action}; this one is {State}.");
        }
    }
}
