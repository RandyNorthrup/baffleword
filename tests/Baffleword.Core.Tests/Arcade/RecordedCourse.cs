// <copyright file="RecordedCourse.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>A weekly course played to its end, with the input the online service would receive.</summary>
/// <param name="Week">The week.</param>
/// <param name="Seed">The course's seed.</param>
/// <param name="Input">The recorded input.</param>
/// <param name="Played">How long the player played.</param>
/// <param name="Score">The run's score.</param>
/// <param name="Words">How many words the player found.</param>
internal sealed record RecordedCourse(DateOnly Week, BoardSeed Seed, byte[] Input, TimeSpan Played, int Score, int Words)
{
    /// <summary>Plays the course: the longest word left every three seconds, until each stage can be banked.</summary>
    /// <param name="week">The week.</param>
    /// <param name="solver">Finds the words.</param>
    /// <returns>The finished course.</returns>
    public static RecordedCourse Play(DateOnly week, IBoardSolver solver)
    {
        ArcadeCatalog catalog = ArcadeCatalog.Default;
        ArcadeChallenge challenge = ArcadeChallenge.Weekly(catalog, week);
        ArcadeRun run = ArcadeRun.Start(challenge.World, challenge.Seed, catalog.Tuning);
        var input = new ArcadeRecording();
        TimeSpan played = TimeSpan.Zero;
        int count = 0;
        for (int stage = 0; stage < challenge.Scenes.Count; stage++)
        {
            if (stage > 0)
            {
                input.NextStage();
            }

            ArcadeSession session = run.StartLevel(ShippedWords.Dictionary, solver);
            var found = new HashSet<string>(StringComparer.Ordinal);
            for (int turn = 0; turn < 120 && !session.IsOver; turn++)
            {
                TimeSpan step = TimeSpan.FromSeconds(3);
                input.Advance(step);
                played += step;
                session.Advance(step);
                if (session.IsOver)
                {
                    break;
                }

                GameBoard board = session.Board.ToGameBoard();
                string? choice = solver.Solve(board, session.Rules.MinimumWordLength).Where(w => !found.Contains(w)).OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).FirstOrDefault();
                if (choice is not null && WordPathFinder.TryFind(board, choice, out var cells))
                {
                    TilePosition[] path = [.. cells.Select(c => new TilePosition(c.Row, c.Column))];
                    input.Word(path, session.Board.Columns);
                    session.Submit(path).IsValid.Should().BeTrue();
                    found.Add(choice);
                }

                if (!session.IsOver && session.Boss is null && session.Score >= run.Level.Target)
                {
                    input.Bank();
                    session.End();
                }
            }

            run.CompleteLevel(session).Cleared.Should().BeTrue();
            count += found.Count;
        }

        return new RecordedCourse(week, challenge.Seed, input.ToArray(), played, run.TotalScore, count);
    }
}
