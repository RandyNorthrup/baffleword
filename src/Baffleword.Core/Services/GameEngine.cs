// <copyright file="GameEngine.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Exceptions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// Orchestrates the Baffleword game round lifecycle.
/// </summary>
/// <remarks>
/// Every board comes from a seed, so every round can be shared as a board code (<see cref="GameRound.BoardSeed"/>): a
/// seeded, Daily or Practice setup plays its own seed, and any other round draws a fresh 64-bit seed and plays the board
/// it identifies (<see cref="IBoardGenerator.Generate(GameMode, BoardSeed)"/>).
/// </remarks>
public sealed class GameEngine : IGameEngine
{
    private const int WordBits = 32;

    private readonly IBoardGenerator _boardGenerator;
    private readonly IWordValidator _wordValidator;
    private readonly IBoardSolver _boardSolver;
    private readonly IScoringService _scoringService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GameEngine> _logger;
    private readonly IRandomSource? _seedSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameEngine"/> class.
    /// </summary>
    /// <param name="boardGenerator">The board generator.</param>
    /// <param name="wordValidator">The word validator.</param>
    /// <param name="boardSolver">The board solver.</param>
    /// <param name="scoringService">The scoring service.</param>
    /// <param name="timeProvider">The clock used to time rounds.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="seedSource">
    /// Where the seeds of random boards come from; fresh entropy (<see cref="BoardSeed.CreateRandom"/>) by default.
    /// </param>
    public GameEngine(
        IBoardGenerator boardGenerator,
        IWordValidator wordValidator,
        IBoardSolver boardSolver,
        IScoringService scoringService,
        TimeProvider timeProvider,
        ILogger<GameEngine> logger,
        IRandomSource? seedSource = null)
    {
        _boardGenerator = boardGenerator ?? throw new ArgumentNullException(nameof(boardGenerator));
        _wordValidator = wordValidator ?? throw new ArgumentNullException(nameof(wordValidator));
        _boardSolver = boardSolver ?? throw new ArgumentNullException(nameof(boardSolver));
        _scoringService = scoringService ?? throw new ArgumentNullException(nameof(scoringService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _seedSource = seedSource;
    }

    /// <inheritdoc/>
    public GameRound? CurrentRound { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a round with <paramref name="setup"/> has its board solved when it starts: Casual
    /// rounds (for the words-left panel), rounds with hints, and Daily rounds (so their record knows the board's word
    /// count from the moment the attempt is spent).
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <returns><see langword="true"/> if the board is solved at the start of the round.</returns>
    public static bool SolvesAtStart(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return setup.Style is PlayStyle.Casual or PlayStyle.Daily || setup.HintsEnabled;
    }

    /// <inheritdoc/>
    public GameRound StartRound(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Starting new {Style} {Mode} round (variants '{Variants}', seed {Seed}) with {Duration} timer and min length {MinLength}",
                setup.PlayStyleKey,
                setup.Board,
                setup.VariantsKey,
                setup.BoardSeed?.Code ?? "none",
                setup.TimerDuration,
                setup.MinimumWordLength);
        }

        // A random board is the board of a fresh seed, so it can be shared like any other.
        BoardSeed seed = setup.BoardSeed ?? NextSeed();
        GameBoard board = _boardGenerator.Generate(setup.Board, seed);
        var round = new GameRound(board, setup, _timeProvider) { BoardSeed = seed };

        // Casual counts the words left to find, hints point at unfound words and a Daily records the board's word count
        // when its attempt is spent, so those rounds know the board's words from the start. Other rounds (Tournament
        // among them) solve the board only when they end, as they always have.
        if (SolvesAtStart(setup))
        {
            Solve(round);
        }

        CurrentRound = round;
        return CurrentRound;
    }

    /// <inheritdoc/>
    public GameRound StartRound(TimeSpan timerDuration, int minimumWordLength, GameMode mode = GameMode.Standard)
    {
        return StartRound(GameSetup.ForRules(mode, timerDuration, minimumWordLength));
    }

    /// <inheritdoc/>
    public WordResult SubmitWord(string word)
    {
        if (CurrentRound is null || CurrentRound.State != GameRoundState.Playing)
        {
            throw new GameStateException("No active round to submit words to.");
        }

        string normalizedWord = word.Trim().ToUpperInvariant();
        TimeSpan elapsedPlayTime = CurrentRound.ElapsedPlayTime;

        // Check for duplicate first
        if (CurrentRound.HasBeenSubmitted(normalizedWord))
        {
            var duplicateResult = new WordResult(normalizedWord, WordStatus.AlreadyFound, 0, elapsedPlayTime);
            CurrentRound.AddWordResult(duplicateResult);
            return duplicateResult;
        }

        WordStatus status = _wordValidator.Validate(normalizedWord, CurrentRound.Board, CurrentRound.MinimumWordLength);
        int points = status == WordStatus.Valid ? _scoringService.CalculateWordScore(normalizedWord, CurrentRound.Mode) : 0;

        var result = new WordResult(normalizedWord, status, points, elapsedPlayTime);

        // Too-short attempts are feedback only: they are not recorded and never count as mistakes.
        if (status == WordStatus.TooShort)
        {
            return result;
        }

        CurrentRound.AddWordResult(result);

        if (status == WordStatus.Valid && _logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Valid word '{Word}' submitted for {Points} points", normalizedWord, points);
        }

        return result;
    }

    /// <inheritdoc/>
    public GameRound EndRound()
    {
        if (CurrentRound is null)
        {
            throw new GameStateException("No active round to end.");
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Ending round with score {Score}", CurrentRound.Score);
        }

        CurrentRound.State = GameRoundState.Ended;

        // Solve the board to find all possible words, unless the round already did when it started.
        if (CurrentRound.AllPossibleWords is null)
        {
            Solve(CurrentRound);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Round complete: {FoundWords}/{TotalWords} words ({Percentage:F1}%)",
                CurrentRound.ValidWordCount,
                CurrentRound.TotalPossibleWords,
                CurrentRound.CompletionPercentage);
        }

        GameRound completedRound = CurrentRound;
        CurrentRound = null;
        return completedRound;
    }

    /// <inheritdoc/>
    public void PauseRound()
    {
        if (CurrentRound is null || CurrentRound.State != GameRoundState.Playing)
        {
            throw new GameStateException("No active round to pause.");
        }

        CurrentRound.State = GameRoundState.Paused;
        _logger.LogDebug("Round paused");
    }

    /// <inheritdoc/>
    public void ResumeRound()
    {
        if (CurrentRound is null || CurrentRound.State != GameRoundState.Paused)
        {
            throw new GameStateException("No paused round to resume.");
        }

        CurrentRound.State = GameRoundState.Playing;
        _logger.LogDebug("Round resumed");
    }

    private BoardSeed NextSeed()
    {
        if (_seedSource is not { } source)
        {
            return BoardSeed.CreateRandom();
        }

        ulong high = source.NextUInt32();
        ulong low = source.NextUInt32();
        return new BoardSeed((high << WordBits) | low);
    }

    private void Solve(GameRound round)
    {
        IReadOnlyList<string> allWords = _boardSolver.Solve(round.Board, round.MinimumWordLength);
        round.AllPossibleWords = allWords;
        round.TotalPossibleWords = allWords.Count;
    }
}
