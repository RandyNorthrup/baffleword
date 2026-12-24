// <copyright file="MathAwards.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Services;

/// <summary>Records a scored math goal once and presents its newly earned badges.</summary>
/// <param name="achievements">Counts the goals toward achievements.</param>
/// <param name="toasts">Shows the new badges.</param>
public sealed class MathAwards(IAchievementService achievements, IToastService toasts)
{
    /// <summary>Handles an accepted scoring path that advances the board objective.</summary>
    /// <param name="round">Board after scoring.</param>
    /// <param name="path">The accepted tiles.</param>
    /// <param name="daily">Whether this is a ranked daily attempt.</param>
    public void Record(MathRound round, IReadOnlyList<BoardCell> path, bool daily)
    {
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(path);
        switch (round.Mode)
        {
            case MathPuzzleMode.SumHunt:
                if (path.Count >= 6)
                {
                    Event("math.long-sum");
                }

                if (round.Complete)
                {
                    Event("math.boards-cleared");
                }

                break;
            case MathPuzzleMode.EquationPath:
                Event("math.equations");
                if (MathExpression.RequiresPrecedence(string.Concat(path.Select(c => c.Letter))))
                {
                    Event("math.precedence");
                }

                break;
            case MathPuzzleMode.MakeTheTarget when daily:
                Event("math.daily-exact");
                break;
            case MathPuzzleMode.WordSums:
                Event("math.word-targets");
                if (round.Complete && round.Board.Columns == 6)
                {
                    Event("math.perfect-match");
                }

                break;
            default:
                break;
        }
    }

    /// <summary>Reports the consecutive days returned from saved Daily Math results.</summary>
    /// <param name="days">The current streak.</param>
    public void DailyStreak(int days) => Show(achievements.RecordBest("math.best-daily-streak", days));

    private void Event(string counter) => Show(achievements.RecordEvent(counter));

    private void Show(IReadOnlyList<Achievement> earned)
    {
        foreach (Achievement achievement in earned)
        {
            toasts.Show(achievement);
        }
    }
}
