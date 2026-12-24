// <copyright file="MathRound.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <summary>A math round on a solved board. A trace can earn points only once.</summary>
public sealed class MathRound
{
    private readonly Dictionary<string, int> _answers;
    private readonly IScoringService _scoring;
    private readonly GameMode _boardMode;
    private readonly HashSet<string> _found = new(StringComparer.Ordinal);
    private readonly HashSet<int> _matched = [];

    /// <summary>Initializes a new instance of the <see cref="MathRound"/> class on a solved board.</summary>
    /// <param name="mode">The selected mode.</param>
    /// <param name="practice">The learning preset.</param>
    /// <param name="board">The board.</param>
    /// <param name="targets">Reachable targets.</param>
    /// <param name="answers">Solved expressions or words.</param>
    /// <param name="scoring">Word scoring rules.</param>
    /// <param name="boardMode">The word board size.</param>
    internal MathRound(MathPuzzleMode mode, MathPractice practice, GameBoard board, int[] targets, Dictionary<string, int> answers, IScoringService scoring, GameMode boardMode)
    {
        Mode = mode;
        Practice = practice;
        Board = board;
        Targets = targets;
        _answers = answers;
        _scoring = scoring;
        _boardMode = boardMode;
        Goal = mode switch
        {
            MathPuzzleMode.EquationPath => answers.Count,
            MathPuzzleMode.MakeTheTarget => answers.Values.Count(value => value == targets[0]),
            _ when practice == MathPractice.MakeTen => 6,
            _ => targets.Length,
        };
    }

    /// <summary>Gets the rule used for submitted traces.</summary>
    public MathPuzzleMode Mode { get; }

    /// <summary>Gets the practice preset.</summary>
    public MathPractice Practice { get; }

    /// <summary>Gets the dealt board.</summary>
    public GameBoard Board { get; }

    /// <summary>Gets the target numbers.</summary>
    public IReadOnlyList<int> Targets { get; }

    /// <summary>Gets the number of goals on this board.</summary>
    public int Goal { get; }

    /// <summary>Gets the number of goals met.</summary>
    public int Progress { get; private set; }

    /// <summary>Gets the score including any completion bonus.</summary>
    public int Score { get; private set; }

    /// <summary>Gets the longest scoring path.</summary>
    public int LongestPath { get; private set; }

    /// <summary>Gets the number of scoring traces containing at least five tiles.</summary>
    public int LongFinds { get; private set; }

    /// <summary>Gets every scoring trace, even when its result is a near miss.</summary>
    public int ScoringFinds { get; private set; }

    /// <summary>Gets a value indicating whether every goal is met.</summary>
    public bool Complete => Progress == Goal;

    /// <summary>Gets whether a target is marked found.</summary>
    /// <param name="value">The target number.</param>
    /// <returns>Whether a trace matched it.</returns>
    public bool HasMatched(int value) => _matched.Contains(value);

    /// <summary>Finds a starting tile for a remaining goal.</summary>
    /// <returns>A starting tile, or null after completion.</returns>
    public BoardCell? Hint()
    {
        if (Complete)
        {
            return null;
        }

        foreach ((string expression, int value) in _answers)
        {
            bool needed = Mode switch
            {
                MathPuzzleMode.EquationPath => true,
                MathPuzzleMode.MakeTheTarget => Targets[0] == value,
                _ when Practice == MathPractice.MakeTen => value == 10,
                _ => Targets.Contains(value) && !_matched.Contains(value),
            };
            if (needed && !_found.Contains(expression) && WordPathFinder.TryFind(Board, expression, out IReadOnlyList<BoardCell> path))
            {
                return path[0];
            }
        }

        return null;
    }

    /// <summary>Scores a trace and returns feedback for the player.</summary>
    /// <param name="path">The traced board cells in order.</param>
    /// <returns>The result to display by the board.</returns>
    public string Submit(IReadOnlyList<BoardCell> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Complete || path.Count < 2 || !ValidPath(path))
        {
            return "Trace at least two touching tiles. Use each tile once.";
        }

        if (Mode is MathPuzzleMode.MakeTheTarget or MathPuzzleMode.EquationPath && path.Count > MathBoardSolver.PathLimit)
        {
            return $"Use up to {MathBoardSolver.PathLimit} tiles for an expression.";
        }

        string expression = string.Concat(path.Select(cell => cell.Letter));
        int value;
        if (Mode == MathPuzzleMode.SumHunt)
        {
            value = expression.Sum(c => c - '0');
        }
        else if (!_answers.TryGetValue(expression, out value))
        {
            return Mode == MathPuzzleMode.WordSums ? "Try another word." : "Try another expression.";
        }

        bool matches = Targets.Contains(value);
        int points = PathPoints(path.Count);
        bool goal;
        switch (Mode)
        {
            case MathPuzzleMode.WordSums:
                goal = matches && !_matched.Contains(value);
                points = _scoring.CalculateWordScore(expression, _boardMode) * (goal ? 2 : 1);
                break;
            case MathPuzzleMode.EquationPath:
                goal = true;
                points += expression.Count(c => c is '×' or '÷');
                string[] sides = expression.Split('=');
                if (sides.All(side => side.Any(c => !char.IsAsciiDigit(c))))
                {
                    points += points / 2;
                }

                break;
            case MathPuzzleMode.MakeTheTarget:
                goal = matches;
                if (!matches)
                {
                    points = Math.Abs(value - Targets[0]) <= 5 && Practice != MathPractice.TimesTables ? 1 : 0;
                }

                break;
            default:
                goal = matches;
                points = matches ? points : 0;
                if (matches && Practice != MathPractice.MakeTen && _matched.Contains(value))
                {
                    return $"{value} already found.";
                }

                break;
        }

        if (points == 0)
        {
            return $"{value} · Try another path.";
        }

        if (!_found.Add(expression))
        {
            return "Already found.";
        }

        if (goal)
        {
            _matched.Add(value);
            Progress++;
        }

        Score += points;
        ScoringFinds++;
        LongFinds += path.Count >= 5 ? 1 : 0;
        LongestPath = Math.Max(LongestPath, path.Count);
        if (Complete)
        {
            Score += Score / 4;
        }

        string label = Mode == MathPuzzleMode.SumHunt ? string.Join(" + ", path.Select(cell => cell.Letter)) : expression;
        return string.Create(CultureInfo.InvariantCulture, $"{label}{(Mode == MathPuzzleMode.EquationPath ? string.Empty : $" = {value}")} · +{points}");
    }

    /// <summary>Computes the A-to-Z letter sum.</summary>
    /// <param name="word">A solved word.</param>
    /// <returns>The sum.</returns>
    internal static int WordValue(string word) => word.Sum(letter => letter - 'A' + 1);

    private static int PathPoints(int length) => length switch { 2 => 1, 3 => 2, 4 => 3, 5 => 5, 6 => 8, _ => 11 };

    private bool ValidPath(IReadOnlyList<BoardCell> path)
    {
        ulong used = 0;
        for (int i = 0; i < path.Count; i++)
        {
            BoardCell cell = path[i];
            if (cell.Row >= Board.Rows || cell.Column >= Board.Columns || !ReferenceEquals(Board[cell.Row, cell.Column], cell)
                || cell.IsBlocked || (i > 0 && !cell.IsAdjacentTo(path[i - 1])))
            {
                return false;
            }

            ulong bit = 1UL << ((cell.Row * Board.Columns) + cell.Column);
            if ((used & bit) != 0)
            {
                return false;
            }

            used |= bit;
        }

        return true;
    }
}
