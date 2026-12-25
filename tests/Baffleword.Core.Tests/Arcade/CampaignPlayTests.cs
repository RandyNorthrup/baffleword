// <copyright file="CampaignPlayTests.cs" company="Randy Northrup">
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

public sealed class CampaignPlayTests
{
    // How many times over a level's own time may last for a player who finds the longest word every three seconds,
    // which no person keeps up. Past that, its tiles hand back time as fast as the clock spends it.
    private const double LongestPlay = 12;

    [Theory]
    [InlineData("glacier", 5)]
    [InlineData("jungle", 4)]
    public void ASlowBossFightKeepsAnUnusedWordReachableAfterHazardsLand(string worldId, int secondsPerWord)
    {
        ArcadeLevelDefinition level = ArcadeCatalog.Default.GetWorld(worldId).Levels[^1];
        var random = SeededRandomSource.FromSeed(73UL + (ulong)level.Number);
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        var session = new ArcadeSession(ArcadeSessionRules.ForLevel(level), new BoardSeed(777UL + (ulong)level.Number), ShippedWords.Dictionary, solver);
        var found = new HashSet<string>(StringComparer.Ordinal);
        int pathsOpened = 0;
        while (!session.IsOver)
        {
            ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(secondsPerWord));
            pathsOpened += tick.Effects.Count(e => e.Effect is AdventureActionEffect { Id: "path-opened" });
            if (session.IsOver)
            {
                break;
            }

            GameBoard board = session.Board.ToGameBoard();
            string[] unseen = [.. solver.Solve(board, session.Rules.MinimumWordLength).Where(w => !found.Contains(w)).Order(StringComparer.Ordinal)];
            unseen.Should().NotBeEmpty("the player should be able to respond to the boss at {0}", session.Timer.Elapsed);
            int length = session.Rules.MinimumWordLength + random.NextInt(3);
            string[] shortWords = [.. unseen.Where(w => w.Length <= length)];
            if (shortWords.Length == 0)
            {
                continue;
            }

            string word = shortWords[random.NextInt(shortWords.Length)];
            WordPathFinder.TryFind(board, word, out var cells).Should().BeTrue();
            ArcadeWordResult result = session.Submit([.. cells.Select(cell => new TilePosition(cell.Row, cell.Column))]);
            result.IsValid.Should().BeTrue();
            found.Add(word);
            pathsOpened += result.Effects.Count(e => e.Effect is AdventureActionEffect { Id: "path-opened" });
        }

        pathsOpened.Should().BeGreaterThan(0);
        found.Count.Should().BeGreaterThan(20);
    }

    [Theory(Timeout = 120_000)]
    [InlineData("meadow")]
    [InlineData("glacier")]
    [InlineData("caldera")]
    [InlineData("storm")]
    [InlineData("sands")]
    [InlineData("foundry")]
    [InlineData("library")]
    [InlineData("void")]
    [InlineData("neon")]
    [InlineData("jungle")]
    [InlineData("atlantis")]
    [InlineData("amusement")]
    public void EachCampaignCanBeClearedThroughRealWordTraces(string worldId)
    {
        ArcadeWorld world = ArcadeCatalog.Default.GetWorld(worldId);
        world.Levels.Should().HaveCount(11);
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        ArcadeRun run = ArcadeRun.Start(world, new BoardSeed(777));
        for (int level = 1; level <= world.Levels.Count; level++)
        {
            ArcadeSession session = run.StartLevel(ShippedWords.Dictionary, solver);
            var found = new HashSet<string>(StringComparer.Ordinal);
            TimeSpan limit = world.Levels[level - 1].Timer * LongestPlay;
            while (!session.IsOver && session.Timer.Elapsed < limit)
            {
                TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
                session.Advance(TimeSpan.FromSeconds(3));
                if (session.IsOver)
                {
                    break;
                }

                GameBoard board = session.Board.ToGameBoard();
                string? word = solver.Solve(board, session.Rules.MinimumWordLength)
                    .Where(w => !found.Contains(w))
                    .OrderByDescending(w => w.Length)
                    .ThenBy(w => w, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (word is not null && WordPathFinder.TryFind(board, word, out var path))
                {
                    ArcadeWordResult submitted = session.Submit([.. path.Select(c => new TilePosition(c.Row, c.Column))]);
                    submitted.IsValid.Should().BeTrue($"{world.Name} level {level} must accept its solved word {word}");
                    found.Add(word);
                }
            }

            session.IsOver.Should().BeTrue($"{world.Name} level {level} must run out of time however well it is played");
            ArcadeLevelResult result = run.CompleteLevel(session);
            result.Stars.Should().BeGreaterThan(0, $"{world.Name} level {level} should be winnable through its normal timer and scoring");
        }

        run.LevelsCleared.Should().Be(11);
        run.IsOver.Should().BeTrue();
    }
}
