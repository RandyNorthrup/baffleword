// <copyright file="MathBoardFactory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>Deals seeded math boards and chooses targets only from verified solutions on the deal.</summary>
/// <param name="words">Deals the letters of Word Sums.</param>
/// <param name="solver">Finds the words on a deal.</param>
/// <param name="scoring">Scores the words found.</param>
public sealed class MathBoardFactory(IBoardGenerator words, IBoardSolver solver, IScoringService scoring)
{
    private const int Attempts = 64;

    /// <summary>Creates a reproducible game and its answer index.</summary>
    /// <param name="mode">Puzzle mode.</param>
    /// <param name="size">Four, five or six tiles per side.</param>
    /// <param name="difficulty">Difficulty setting.</param>
    /// <param name="seed">Seed to share or replay.</param>
    /// <param name="practice">Optional learning preset.</param>
    /// <returns>The playable round.</returns>
    public MathRound Create(MathPuzzleMode mode, int size, MathDifficulty difficulty, BoardSeed seed, MathPractice practice = MathPractice.None)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 4);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, 6);
        if (!Enum.IsDefined(mode) || !Enum.IsDefined(difficulty) || !Enum.IsDefined(practice))
        {
            throw new ArgumentException("Unknown math rules.");
        }

        if (practice != MathPractice.None)
        {
            mode = practice == MathPractice.TimesTables ? MathPuzzleMode.MakeTheTarget : MathPuzzleMode.SumHunt;
            size = 4;
            difficulty = MathDifficulty.Easy;
        }

        int count = (size - 1) * 2;
        int targetLimit = difficulty switch { MathDifficulty.Hard => 200, MathDifficulty.Easy when practice != MathPractice.TimesTables => 20, _ => 100 };
        var random = SeededRandomSource.FromSeedAndStream(seed.Value, 0x4D415448);
        GameMode boardMode = size switch { 4 => GameMode.Standard, 5 => GameMode.BigBoard, _ => GameMode.SuperBoard };
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (mode == MathPuzzleMode.WordSums)
            {
                GameBoard board = words.Generate(boardMode, attempt == 0 ? seed : new BoardSeed(random.NextUInt32()));
                var answers = solver.Solve(board, size == 4 ? 3 : 4).ToDictionary(word => word, MathRound.WordValue, StringComparer.Ordinal);
                int[] values = [.. answers.Values.Distinct().Order()];
                int options = difficulty switch
                {
                    MathDifficulty.Easy => Math.Max(count, values.Length / 3),
                    MathDifficulty.Medium => Math.Max(count, values.Length * 2 / 3),
                    _ => values.Length,
                };
                int[] targets = PickTargets(values.Take(options), count, random);
                if (targets.Length == count)
                {
                    return new MathRound(mode, practice, board, targets, answers, scoring, boardMode);
                }
            }
            else
            {
                GameBoard board = Deal(mode, size, difficulty, practice, random);
                Dictionary<string, int> answers = MathBoardSolver.Solve(board, mode, difficulty, practice);
                if (answers.Count == 0)
                {
                    continue;
                }

                int[] targets = mode switch
                {
                    MathPuzzleMode.EquationPath => [],
                    MathPuzzleMode.MakeTheTarget => PickTargets(answers.Values.Where(v => v > 0 && v <= targetLimit).GroupBy(v => v).Where(g => practice == MathPractice.TimesTables || g.Count() >= 3).Select(g => g.Key), 1, random),
                    _ when practice == MathPractice.MakeTen => answers.Values.Count(v => v == 10) >= count ? [10] : [],
                    _ => PickTargets(answers.Values, count, random),
                };
                if ((mode == MathPuzzleMode.EquationPath && answers.Count >= count) || targets.Length == (mode == MathPuzzleMode.SumHunt && practice != MathPractice.MakeTen ? count : 1))
                {
                    return new MathRound(mode, practice, board, targets, answers, scoring, boardMode);
                }
            }
        }

        throw new InvalidOperationException("Couldn't find enough reachable targets for this board.");
    }

    private static int[] PickTargets(IEnumerable<int> values, int count, SeededRandomSource random)
    {
        int[] ordered = [.. values.Distinct().Order()];
        if (ordered.Length < count)
        {
            return [];
        }

        int[] targets = new int[count];
        for (int i = 0; i < count; i++)
        {
            int start = i * ordered.Length / count;
            int end = (i + 1) * ordered.Length / count;
            targets[i] = ordered[start + random.NextInt(end - start)];
        }

        return targets;
    }

    private static GameBoard Deal(MathPuzzleMode mode, int size, MathDifficulty difficulty, MathPractice practice, SeededRandomSource random)
    {
        string digits = difficulty switch { MathDifficulty.Easy => "1122334455", MathDifficulty.Medium => "112233445566778899", _ => "0123456789" };
        string operators = difficulty switch { MathDifficulty.Easy => "+", MathDifficulty.Medium when mode == MathPuzzleMode.EquationPath => "+−", MathDifficulty.Medium => "+−×", _ => "+−×÷" };
        if (practice == MathPractice.TimesTables)
        {
            digits = "0123456789";
            operators = "×";
        }

        char[] faces = new char[size * size];
        int equals = mode == MathPuzzleMode.EquationPath ? Math.Min(2, size - 3) : 0;
        int operatorCount = mode == MathPuzzleMode.SumHunt ? 0 : faces.Length / 3;
        for (int i = 0; i < faces.Length; i++)
        {
            string pool = i < equals + operatorCount ? operators : digits;
            faces[i] = i < equals ? '=' : pool[random.NextInt(pool.Length)];
        }

        random.Shuffle(faces.AsSpan());
        var cells = new BoardCell[size][];
        for (int row = 0; row < size; row++)
        {
            cells[row] = new BoardCell[size];
            for (int col = 0; col < size; col++)
            {
                cells[row][col] = new BoardCell(faces[(row * size) + col].ToString(CultureInfo.InvariantCulture), row, col);
            }
        }

        return new GameBoard(cells);
    }
}
