// <copyright file="ArcadeBoardGoal.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <summary>A stage's optional scoring objective. Lighting belongs to board positions and survives cascades.</summary>
public sealed class ArcadeBoardGoal
{
    /// <summary>The bonus for solving the Golden Word clue.</summary>
    public const int GoldenBonus = 750;

    /// <summary>The bonus for lighting every space.</summary>
    public const int LightBonus = 1000;

    private readonly HashSet<TilePosition> _lit = [];
    private readonly HashSet<TilePosition> _spaces;

    /// <summary>Initializes a new instance of the <see cref="ArcadeBoardGoal"/> class on a freshly dealt board.</summary>
    /// <param name="kind">The goal identifier from the stage definition.</param>
    /// <param name="board">The playable board.</param>
    public ArcadeBoardGoal(ArcadeBoardGoalKind kind, ArcadeBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        Kind = kind;
        _spaces = kind == ArcadeBoardGoalKind.LightBoard ? [.. board.Positions.Where(p => board.TileAt(p).Face.Length > 0)] : [];
    }

    /// <summary>Gets the catalog identifier.</summary>
    public ArcadeBoardGoalKind Kind { get; }

    /// <summary>Gets the hidden word. The player sees only its first letter and length.</summary>
    public string Word { get; private set; } = string.Empty;

    /// <summary>Gets the lit spaces.</summary>
    public IReadOnlySet<TilePosition> Lit => _lit;

    /// <summary>Gets how many spaces must be lit.</summary>
    public int SpaceCount => _spaces.Count;

    /// <summary>Gets a value indicating whether the stage has already paid its goal bonus.</summary>
    public bool Complete { get; private set; }

    /// <summary>Keeps the Golden Word reachable after a deal, hazard, consumable or cascade.</summary>
    /// <param name="board">Current board.</param>
    /// <param name="solver">The game's dictionary solver.</param>
    /// <param name="found">Words already scored on this board.</param>
    /// <param name="minimumLength">The shortest word the stage accepts.</param>
    public void Refresh(ArcadeBoard board, IBoardSolver solver, IReadOnlySet<string> found, int minimumLength)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(solver);
        ArgumentNullException.ThrowIfNull(found);
        if (Kind != ArcadeBoardGoalKind.GoldenWord || Complete)
        {
            return;
        }

        GameBoard letters = board.ToGameBoard();
        if (Word.Length != 0 && !found.Contains(Word) && WordPathFinder.TryFind(letters, Word, out _))
        {
            return;
        }

        Word = solver.Solve(letters, minimumLength).Where(w => !found.Contains(w) && QuietWords.MayAsk(w))
            .OrderBy(w => Math.Abs(6 - w.Length)).ThenBy(w => w, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty;
    }

    /// <summary>Records one valid trace and returns its one-time goal bonus.</summary>
    /// <param name="word">Accepted word.</param>
    /// <param name="path">Squares traced by the player.</param>
    /// <returns>Extra points earned by this word.</returns>
    public int Accept(string word, IReadOnlyList<TilePosition> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Complete)
        {
            return 0;
        }

        if (Kind == ArcadeBoardGoalKind.GoldenWord)
        {
            Complete = Word.Length > 0 && Word == word;
            return Complete ? GoldenBonus : 0;
        }

        foreach (TilePosition square in path.Where(_spaces.Contains))
        {
            _lit.Add(square);
        }

        Complete = _lit.Count > 0 && _lit.Count == SpaceCount;
        return Complete ? LightBonus : 0;
    }
}
