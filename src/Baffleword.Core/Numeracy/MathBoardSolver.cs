// <copyright file="MathBoardSolver.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

using Baffleword.Core.Models;

/// <summary>Indexes legal expressions on adjacent, unrepeated tiles.</summary>
internal static class MathBoardSolver
{
    /// <summary>Maximum traced tiles in the arithmetic solution index.</summary>
    public const int PathLimit = 7;

    /// <summary>Indexes solutions up to the path limit.</summary>
    /// <param name="board">The dealt board.</param>
    /// <param name="mode">The math rules.</param>
    /// <param name="difficulty">The number and target limits.</param>
    /// <param name="practice">The learning preset.</param>
    /// <returns>Expressions and their values.</returns>
    public static Dictionary<string, int> Solve(GameBoard board, MathPuzzleMode mode, MathDifficulty difficulty, MathPractice practice)
    {
        var answers = new Dictionary<string, int>(StringComparer.Ordinal);
        var sums = new HashSet<int>();
        char[] trace = new char[PathLimit];
        int limit = difficulty switch { MathDifficulty.Easy => 20, MathDifficulty.Medium when mode == MathPuzzleMode.MakeTheTarget => 100, MathDifficulty.Medium => 50, _ => 200 };
        int digits = practice == MathPractice.TimesTables ? 2 : (int)difficulty + 1;
        if (practice == MathPractice.TimesTables)
        {
            limit = 100;
        }

        foreach (BoardCell cell in board.AllCells)
        {
            Visit(cell, 0, 0, 0, 0, -1, 0);
        }

        return answers;

        void Visit(BoardCell cell, ulong used, int depth, int sum, int digitRun, int equals, int ops)
        {
            ulong bit = 1UL << ((cell.Row * board.Columns) + cell.Column);
            if ((used & bit) != 0)
            {
                return;
            }

            char face = cell.Letter[0];
            trace[depth] = face;
            if (mode == MathPuzzleMode.SumHunt)
            {
                sum += face - '0';
                if (sum > limit || (practice == MathPractice.MakeTen && sum > 10))
                {
                    return;
                }

                bool needed = practice == MathPractice.MakeTen ? sum == 10 : depth > 0 && sums.Add(sum);
                if (depth > 0 && needed)
                {
                    answers.TryAdd(new string(trace, 0, depth + 1), sum);
                }
            }
            else if (char.IsAsciiDigit(face))
            {
                if (digitRun == digits || (digitRun > 0 && trace[depth - digitRun] == '0'))
                {
                    return;
                }

                digitRun++;
                ReadOnlySpan<char> expression = trace.AsSpan(0, depth + 1);
                if (mode == MathPuzzleMode.EquationPath && equals > 0
                    && MathExpression.TryEvaluate(expression[..equals], difficulty, out int left)
                    && MathExpression.TryEvaluate(expression[(equals + 1)..], difficulty, out int right) && left == right)
                {
                    answers.TryAdd(expression.ToString(), left);
                }
                else if (mode == MathPuzzleMode.MakeTheTarget && ops > 0)
                {
                    MathDifficulty numberLimit = practice == MathPractice.TimesTables ? MathDifficulty.Medium : difficulty;
                    if (MathExpression.TryEvaluate(expression, numberLimit, out int value) && value >= -5 && value <= limit + 5
                        && (practice != MathPractice.TimesTables || IsTimesTable(expression)))
                    {
                        answers.TryAdd(expression.ToString(), value);
                    }
                }
            }
            else
            {
                if (digitRun == 0 || (face == '=' && equals >= 0) || (practice == MathPractice.TimesTables && ops > 0))
                {
                    return;
                }

                digitRun = 0;
                if (face == '=')
                {
                    equals = depth;
                }
                else
                {
                    ops++;
                }
            }

            if (depth + 1 < PathLimit)
            {
                foreach (BoardCell adjacent in board.GetNeighbors(cell))
                {
                    Visit(adjacent, used | bit, depth + 1, sum, digitRun, equals, ops);
                }
            }
        }
    }

    private static bool IsTimesTable(ReadOnlySpan<char> expression)
    {
        int times = expression.IndexOf('×');
        return times > 0 && Factor(expression[..times]) && Factor(expression[(times + 1)..]);
    }

    private static bool Factor(ReadOnlySpan<char> number) =>
        (number.Length == 1 && number[0] is >= '2' and <= '9') || number.SequenceEqual("10");
}
