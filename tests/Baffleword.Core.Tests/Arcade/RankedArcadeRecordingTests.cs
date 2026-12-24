// <copyright file="RankedArcadeRecordingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class RankedArcadeRecordingTests
{
    [Fact]
    public void ReplayingTheWeeklyCourseReconstructsAllThreeScoresFromInputAlone()
    {
        DateOnly week = new(2026, 11, 23);
        ArcadeCatalog catalog = ArcadeCatalog.Default;
        ArcadeChallenge challenge = ArcadeChallenge.Weekly(catalog, week);
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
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

        var result = ArcadeRecording.Verify(input.ToArray(), challenge.Seed, week, ShippedWords.Dictionary, solver, played, TestContext.Current.CancellationToken);
        result.Score.Should().Be(run.TotalScore);
        result.Words.Should().Be(count);
        result.Clears.Should().Be(3);
        result.Milliseconds.Should().Be((long)played.TotalMilliseconds);
    }

    [Fact]
    public void AnUnfinishedRunAndUnplayedTimeCannotBeRanked()
    {
        var input = new ArcadeRecording();
        var seed = new BoardSeed(42);
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        input.Advance(TimeSpan.FromSeconds(5));
        Action early = () => ArcadeRecording.Verify(input.ToArray(), seed, null, ShippedWords.Dictionary, solver, TimeSpan.FromSeconds(6), TestContext.Current.CancellationToken);
        early.Should().Throw<InvalidDataException>().WithMessage("*unfinished*");
        Action tooFast = () => ArcadeRecording.Verify(input.ToArray(), seed, null, ShippedWords.Dictionary, solver, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        tooFast.Should().Throw<InvalidDataException>().WithMessage("*clock*");
    }
}
