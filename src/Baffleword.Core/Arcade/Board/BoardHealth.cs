// <copyright file="BoardHealth.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Services;

/// <summary>
/// Keeps a living board from running dry: a board is healthy when the solver finds at least
/// <see cref="MinimumWords"/> words on it, counting only tiles that can be traced and leaving wildcards out, so the
/// count never includes a word the board may not really hold.
/// </summary>
public sealed class BoardHealth
{
    /// <summary>How many times a deal or a cascade is rolled again when the board falls short.</summary>
    public const int MaximumAttempts = 6;

    private readonly IBoardSolver? _solver;
    private readonly int _minimumWordLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardHealth"/> class.
    /// </summary>
    /// <param name="solver">The solver; <see langword="null"/> when <paramref name="minimumWords"/> is 0.</param>
    /// <param name="minimumWordLength">The fewest letters a word needs.</param>
    /// <param name="minimumWords">The fewest words a healthy board holds; 0 accepts every board.</param>
    /// <exception cref="ArgumentException">A minimum is asked for without a solver.</exception>
    public BoardHealth(IBoardSolver? solver, int minimumWordLength, int minimumWords)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumWords);
        if (minimumWords > 0 && solver is null)
        {
            throw new ArgumentException("Counting a board's words needs a solver.", nameof(solver));
        }

        _solver = solver;
        _minimumWordLength = minimumWordLength;
        MinimumWords = minimumWords;
    }

    /// <summary>Gets a health check that accepts every board.</summary>
    public static BoardHealth Any { get; } = new(null, 3, 0);

    /// <summary>Gets the fewest words a healthy board holds.</summary>
    public int MinimumWords { get; }

    /// <summary>
    /// Counts the words on a board, wildcards and untraceable tiles left out.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The number of words; 0 without a solver.</returns>
    public int CountWords(ArcadeBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return _solver?.Solve(board.ToGameBoard(), _minimumWordLength).Count ?? 0;
    }

    /// <summary>
    /// Gets a value indicating whether a board holds enough words.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns><see langword="true"/> when it has at least <see cref="MinimumWords"/> words.</returns>
    public bool IsHealthy(ArcadeBoard board) => MinimumWords == 0 || CountWords(board) >= MinimumWords;
}
