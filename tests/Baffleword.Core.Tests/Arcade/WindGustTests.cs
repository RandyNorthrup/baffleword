// <copyright file="WindGustTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A wind gust marks a row or column for 2 s (its announcement names the line), then turns each of its tiles
/// to another face of its die, in turn; a tile turned in the last 10 s counts as freshly flipped, and a word through
/// three of them counts for Gone with the Wind. The board is seed 42's deal; the gust starts 3 s in.
/// </summary>
public sealed class WindGustTests
{
    [Fact]
    public void AGust_MarksItsLine2sAhead_ThenTurnsItsTilesInTurn_ToOtherFacesOfTheirDice()
    {
        ArcadeSession session = Session();
        string[] before = [.. session.Board.Tiles.Select(tile => tile.Face)];

        ArcadeTick announced = session.Advance(TimeSpan.FromSeconds(1.05));
        WeatherNotice notice = announced.Weather.Should().ContainSingle().Subject;
        IReadOnlyList<TilePosition> line = notice.Line!.SquaresOn(session.Board);
        string[] atTheMark = [.. session.Board.Tiles.Select(tile => tile.Face)];
        List<(TimeSpan At, TilePosition Square)> turns = [];
        for (int i = 0; i < 60; i++)
        {
            ArcadeTick tick = session.Advance(TimeSpan.FromMilliseconds(50));
            turns.AddRange(tick.Effects.Select(effect => effect.Effect).OfType<ChangeFaceEffect>().Select(turn => (session.Timer.Elapsed, turn.Position)));
        }

        (notice.Kind, notice.Phase, notice.StartsAt).Should().Be((WeatherKind.WindGust, WeatherPhase.Announced, TimeSpan.FromSeconds(3)));
        atTheMark.Should().Equal(before, "nothing turns while the line is marked");
        turns.Select(turn => turn.Square).Should().Equal(line, "each tile of the line turns, in turn");
        turns.Select(turn => turn.At).Should().BeInAscendingOrder();
        turns[0].At.Should().BeCloseTo(TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(50));
        turns[^1].At.Should().BeLessThan(TimeSpan.FromSeconds(4), "the gust turns its line within its second");
        foreach (TilePosition square in line)
        {
            ArcadeTile tile = session.Board.TileAt(square);
            tile.Face.Should().NotBe(before[(square.Row * 4) + square.Column]);
            session.Board.Dice[tile.Die].Faces.Should().Contain(tile.Face);
        }
    }

    [Fact]
    public void AWordThroughThreeFreshlyFlippedTiles_CountsForGoneWithTheWind_UntilTheyAre10sOld()
    {
        ArcadeSession session = Session();
        WeatherLine line = session.Advance(TimeSpan.FromSeconds(1.05)).Weather.Single().Line!;
        BombTileTests.Play(session, TimeSpan.FromSeconds(3));
        TilePosition[] path = [.. line.SquaresOn(session.Board).Take(3)];

        ArcadeWordResult fresh = session.Submit(path);

        fresh.FreshlyFlippedTiles.Should().Be(3);
        ArcadeEvents.ForWord(fresh).Should().Equal(new ArcadeCounterEvent(ArcadeEvents.FlippedTileWords, CounterKind.Total, 1));

        ArcadeSession stale = Session();
        WeatherLine staleLine = stale.Advance(TimeSpan.FromSeconds(1.05)).Weather.Single().Line!;
        BombTileTests.Play(stale, TimeSpan.FromSeconds(14));
        ArcadeWordResult old = stale.Submit([.. staleLine.SquaresOn(stale.Board).Take(3)]);
        old.FreshlyFlippedTiles.Should().Be(0, "10 s later the flips are no longer fresh");
        ArcadeEvents.ForWord(old).Should().BeEmpty();
    }

    [Fact]
    public void TheSameSeedAndMoves_GustTheSameLine_AndTurnTheSameFaces()
    {
        static string[] Play(TimeSpan step)
        {
            ArcadeSession session = Session();
            for (TimeSpan played = TimeSpan.Zero; played < TimeSpan.FromSeconds(6); played += step)
            {
                session.Advance(step);
            }

            return [.. session.Board.Tiles.Select(tile => tile.Face)];
        }

        Play(TimeSpan.FromMilliseconds(50)).Should().Equal(Play(TimeSpan.FromSeconds(2)), "the gust's moments fall at the same times whatever the steps");
    }

    private static ArcadeSession Session()
    {
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90) with { Weather = [new(WeatherKind.WindGust, TimeSpan.FromSeconds(3))] };
        return new ArcadeSession(rules, new BoardSeed(42), new AnyWord(), new BoardSolver(new TrieDictionaryProvider(), NullLogger<BoardSolver>.Instance));
    }

    // Takes any string as a word: whatever faces the gust turned, a run of them spells one.
    private sealed class AnyWord : IDictionaryProvider
    {
        public int WordCount => 1;

        public bool IsValidWord(string word) => true;

        public bool HasPrefix(string prefix) => true;
    }
}
