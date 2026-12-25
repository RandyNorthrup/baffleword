// <copyright file="RoamingVisitTests.cs" company="Randy Northrup">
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

public sealed class RoamingVisitTests
{
    public static TheoryData<string> Visitors => new(RoamingCreature.All.Select(c => c.Id));

    [Theory]
    [MemberData(nameof(Visitors))]
    public void EachVisitorHasAReachableStageTelegraphsAndReleasesTheBoard(string id)
    {
        ArcadeCatalog.Default.Worlds.SelectMany(world => world.Levels).Should().Contain(level => level.Visitor == id && level.Boss == null);
        ArcadeSession session = Session(id);
        var notices = new List<VisitNotice>();
        for (int tick = 0; tick < 85; tick++)
        {
            notices.AddRange(session.Advance(TimeSpan.FromSeconds(1)).Visits);
            session.Visits!.Marks.Should().OnlyContain(square => session.Board.Contains(square));
        }

        notices[0].Phase.Should().Be(VisitPhase.Approach);
        notices.Should().Contain(notice => notice.Phase == VisitPhase.Active);
        notices.Should().Contain(notice => notice.Phase == VisitPhase.Leaving);
        notices.Select(notice => notice.Number).Should().OnlyHaveUniqueItems();
        session.Visits!.Phase.Should().Be(VisitPhase.Away);
        session.Board.Bridge.Should().BeNull();
        session.Board.Positions.Should().NotContain(square => session.Board.IsCovered(square));
    }

    [Fact]
    public void SlothHalvesTheClockAndSpiderLinksTheSameCellsForSolvingAndTracing()
    {
        ArcadeSession sloth = Session("sloth");
        Approach(sloth);
        TimeSpan before = sloth.Timer.Remaining;
        sloth.Advance(TimeSpan.FromSeconds(6));
        (before - sloth.Timer.Remaining).Should().Be(TimeSpan.FromSeconds(3));
        ArcadeSession spider = Session("spider");
        Approach(spider);
        var bridge = spider.Board.Bridge!.Value;
        bridge.First.IsAdjacentTo(bridge.Second).Should().BeFalse();
        spider.Board.CanConnect(bridge.First, bridge.Second).Should().BeTrue();
        spider.Board.CanConnect(bridge.Second, bridge.First).Should().BeTrue();
        spider.Board.CanConnect(bridge.First, bridge.First).Should().BeFalse();
        GameBoard board = spider.Board.ToGameBoard();
        board.GetNeighbors(board[bridge.First.Row, bridge.First.Column]).Should().Contain(board[bridge.Second.Row, bridge.Second.Column]);
    }

    [Fact]
    public void ACompanionSlowsThePrimaryArrivalAndCreditsOnlyNewSlothTime()
    {
        ArcadeSession pair = Session("dragon", companion: true);
        pair.Advance(TimeSpan.FromSeconds(11));
        pair.Visits!.Seconds.Should().Be(2);
        pair.Companion!.IsSlowing.Should().BeTrue();
        pair.Board.IsOccupied(pair.Companion.Position).Should().BeTrue();
        pair.Advance(TimeSpan.FromSeconds(2));
        pair.Visits.Seconds.Should().Be(1);
        pair.Advance(TimeSpan.FromSeconds(2));
        pair.Visits.Phase.Should().Be(VisitPhase.Approach);
        pair.Companion.CollectSlothTime().Single(c => c.CounterId == "sloth.seconds-on-board").Value.Should().Be(4);
        pair.Companion.CollectSlothTime().Should().BeEmpty();
        TilePosition first = pair.Companion.Position;
        pair.Advance(TimeSpan.FromSeconds(5));
        pair.Companion.Position.Should().NotBe(first);
        pair.Visits.Phase.Should().Be(VisitPhase.Active);
        pair.Board.IsOccupied(pair.Companion.Position).Should().BeTrue();
        pair.Advance(TimeSpan.FromSeconds(80));
        pair.Board.Positions.Should().NotContain(p => pair.Board.IsOccupied(p));
    }

    [Fact]
    public void SevenLettersDuringAnInhalePreventTheFlamesAndStartANewWarning()
    {
        ArcadeSession game = Session("dragon");
        Approach(game);
        RoamingVisit dragon = game.Visits!;
        TilePosition[] path = [.. game.Board.Positions.Where(game.Board.CanTrace).Take(7)];
        IReadOnlyList<VisitNotice> reaction = dragon.Accept("LETTERS", path, game.Board, game.Timer);
        reaction.Should().Contain(n => n.Points == 250 && n.Phase == VisitPhase.Staggered);
        dragon.Marks.Should().BeEmpty();
        game.Advance(TimeSpan.FromSeconds(2));
        dragon.Phase.Should().Be(VisitPhase.Active);
        dragon.Marks.Should().NotBeEmpty();
        game.Board.Tiles.Should().NotContain(tile => dragon.Burns(tile.Id));
    }

    [Theory]
    [InlineData("dragon", "DRAGON")]
    [InlineData("frost-dragon", "DRAGON")]
    [InlineData("sloth", "SLOTH")]
    public void SpellingAVisitorsNameWhileItIsHereCounts(string id, string word)
    {
        ArcadeSession game = Session(id);
        TilePosition[] path = [.. game.Board.Positions.Take(word.Length)];
        Counters(game.Visits!.Accept(word, path, game.Board, game.Timer)).Should().BeEmpty("nobody is here yet");
        Approach(game);
        Counters(game.Visits.Accept(word, path, game.Board, game.Timer)).Should().ContainSingle(id == "sloth" ? "sloth.word-spelled" : "dragon.word-spelled");
        Counters(game.Visits.Accept("OTHER", path, game.Board, game.Timer)).Should().BeEmpty();

        static IEnumerable<string> Counters(IEnumerable<VisitNotice> notices) =>
            notices.SelectMany(notice => notice.Counters).Select(counter => counter.CounterId).Where(counter => counter.EndsWith(".word-spelled", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("dragon")]
    [InlineData("frost-dragon")]
    public void FireproofNeedsADragonWhoseBreathNeverLanded(string id)
    {
        Fireproof(Session(id), stopBreath: false).Should().BeFalse();
        Fireproof(Session(id), stopBreath: true).Should().BeTrue();

        static bool Fireproof(ArcadeSession game, bool stopBreath)
        {
            Approach(game);
            var notices = new List<VisitNotice>();
            for (int second = 0; second < 40; second++)
            {
                if (stopBreath && game.Visits!.Phase == VisitPhase.Active)
                {
                    notices.AddRange(game.Visits.Accept("LETTERS", [.. game.Board.Positions.Take(7)], game.Board, game.Timer));
                }

                notices.AddRange(game.Advance(TimeSpan.FromSeconds(1)).Visits);
            }

            return notices.SelectMany(notice => notice.Counters).Any(counter => counter.CounterId == "dragon.fireproof-survivals");
        }
    }

    private static ArcadeSession Session(string visitor, bool companion = false)
    {
        var rules = ArcadeSessionRules.ForLevel(ArcadeCatalog.Default.Worlds[0].Levels[0]) with { Visitor = visitor, SlothAssist = companion, StartTime = TimeSpan.FromMinutes(3) };
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        return new ArcadeSession(rules, new BoardSeed(24), ShippedWords.Dictionary, solver);
    }

    private static void Approach(ArcadeSession session)
    {
        for (int second = 0; second < 30 && session.Visits!.Phase != VisitPhase.Active; second++)
        {
            session.Advance(TimeSpan.FromSeconds(1));
        }

        session.Visits!.Phase.Should().Be(VisitPhase.Active);
    }
}
