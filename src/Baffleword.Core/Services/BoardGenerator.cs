// <copyright file="BoardGenerator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Microsoft.Extensions.Logging;

/// <summary>
/// Generates Baffleword game boards using Fisher-Yates shuffle.
/// </summary>
/// <remarks>
/// A board takes its draws in a fixed order: first the shuffle of the mode's dice
/// (<see cref="RandomSourceExtensions.Shuffle{T}(IRandomSource, Span{T})"/>), then one roll per die in row-major
/// order. Seeded boards (<see cref="Generate(GameMode, BoardSeed)"/>) draw from
/// <see cref="SeededRandomSource.FromSeed"/>, so that order, the PCG32 algorithm and the dice sets together define
/// every shared board. Golden-board tests pin all three.
/// </remarks>
public sealed class BoardGenerator : IBoardGenerator
{
    private readonly IRandomSource _random;
    private readonly ILogger<BoardGenerator> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardGenerator"/> class that draws unseeded boards from fresh
    /// entropy (<see cref="RandomSource.CreateUnseeded"/>).
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    public BoardGenerator(ILogger<BoardGenerator> logger)
        : this(logger, RandomSource.CreateUnseeded())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardGenerator"/> class with a specific random source for
    /// unseeded boards.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="random">The random source that <see cref="Generate(GameMode)"/> draws from.</param>
    public BoardGenerator(ILogger<BoardGenerator> logger, IRandomSource random)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardGenerator"/> class with a specific random number generator.
    /// </summary>
    /// <remarks>
    /// Kept for existing callers: <see cref="Generate(GameMode)"/> takes exactly the draws it took before
    /// <see cref="IRandomSource"/> existed. A seeded <see cref="System.Random"/> may give different boards on another
    /// .NET version; use <see cref="Generate(GameMode, BoardSeed)"/> for boards that must reproduce.
    /// </remarks>
    /// <param name="logger">The logger instance.</param>
    /// <param name="random">The random number generator to use.</param>
    public BoardGenerator(ILogger<BoardGenerator> logger, System.Random random)
        : this(logger, new SystemRandomSource(random))
    {
    }

    /// <inheritdoc/>
    public GameBoard Generate(GameMode mode = GameMode.Standard)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Generating new {Mode} game board", mode);
        }

        return Build(mode, _random);
    }

    /// <inheritdoc/>
    public GameBoard Generate(GameMode mode, BoardSeed seed)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Generating {Mode} game board for seed {SeedCode}", mode, seed.Code);
        }

        return Build(mode, SeededRandomSource.FromSeed(seed.Value));
    }

    private GameBoard Build(GameMode mode, IRandomSource random)
    {
        GameModeConfig config = GameModeConfig.ForMode(mode);
        int gridSize = config.GridSize;

        // Copy dice list and shuffle using Fisher-Yates
        Die[] dice = config.Dice.ToArray();
        random.Shuffle(dice.AsSpan());

        // Roll each die and place in grid
        BoardCell[][] cells = new BoardCell[gridSize][];
        for (int row = 0; row < gridSize; row++)
        {
            cells[row] = new BoardCell[gridSize];
        }

        for (int i = 0; i < gridSize * gridSize; i++)
        {
            int row = i / gridSize;
            int col = i % gridSize;
            string face = dice[i].Roll(random);
            bool isBlocked = face.Length == 0;
            cells[row][col] = new BoardCell(face, row, col, isBlocked);
        }

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Board generated successfully ({GridSize}x{GridSize2})", gridSize, gridSize);
        }

        return new GameBoard(cells);
    }
}
