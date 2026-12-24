// <copyright file="FloodTests.cs" company="Randy Northrup">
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
/// During a flood the water rises a row every 12 s from the bottom, never past the row below the top;
/// submerged tiles can't be traced (nor counted by board health); a valid word of 5+ letters drains a row; Pump drains it
/// all and is refused, and kept, on a dry board; a Pearl adds 8 s. The board is seed 42's deal,
/// T P S W / V A N E / I N N E / U P M D; the flood starts 2 s in.
/// </summary>
public sealed class FloodTests
{
    private static readonly ConsumableDefinition _pump = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.DrainWater);

    [Fact]
    public void TheWater_RisesARowEvery12s_FromTheBottom_NeverPastTheRowBelowTheTop()
    {
        (ArcadeSession session, _) = Session(floodSeconds: 60);
        var rows = new List<int>();

        for (int second = 1; second <= 60; second++)
        {
            session.Advance(TimeSpan.FromSeconds(1));
            rows.Add(session.Board.WaterRows);
        }

        rows[0].Should().Be(0, "the flood starts 2 s in");
        rows[1].Should().Be(1, "it rises its first row as it starts");
        rows[12].Should().Be(1);
        rows[13].Should().Be(2, "and another 12 s later");
        rows[25].Should().Be(3);
        rows[59].Should().Be(3, "never past the row below the top");
        session.IsFloodAtItsHighest.Should().BeTrue();
    }

    [Fact]
    public void SubmergedTiles_CantBeTraced_NorCountedByBoardHealth()
    {
        (ArcadeSession session, _) = Session(words: ["UPM"]);
        session.Advance(TimeSpan.FromSeconds(2));

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((3, 0), (3, 1), (3, 2)));

        session.Board.WaterRows.Should().Be(1);
        result.Status.Should().Be(ArcadeWordStatus.Rejected);
        session.Board.ToGameBoard()[3, 0].IsBlocked.Should().BeTrue("the solver counts no word through the water");
        session.Board.ToGameBoard()[2, 0].IsBlocked.Should().BeFalse();
    }

    [Fact]
    public void AWordOf5Letters_DrainsARow_AndAShorterOneDoesnt()
    {
        (ArcadeSession other, _) = Session(words: ["PAN"]);
        (ArcadeSession session, _) = Session(words: ["PANES"]);
        BombTileTests.Play(other, TimeSpan.FromSeconds(14.1));
        BombTileTests.Play(session, TimeSpan.FromSeconds(14.1));
        session.Board.WaterRows.Should().Be(2);

        ArcadeWordResult shortWord = other.Submit(ArcadeSessionTests.Path((0, 1), (1, 1), (1, 2)));
        int afterShort = other.Board.WaterRows;
        ArcadeWordResult longWord = session.Submit(Path(session, "PANES"));

        shortWord.Status.Should().Be(ArcadeWordStatus.Valid);
        afterShort.Should().Be(2, "a 3-letter word drains nothing");
        longWord.Status.Should().Be(ArcadeWordStatus.Valid);
        session.Board.WaterRows.Should().Be(1, "a 5-letter word drains a row");
        longWord.Effects.Select(effect => effect.Effect).OfType<WaterChangedEffect>().Single().Should().Be(new WaterChangedEffect(2, 1, 3));
        ArcadeEvents.ForEffects(longWord.Effects).Should().NotContain(counted => counted.CounterId == ArcadeEvents.TopRowDrains, "the water wasn't at its highest");
    }

    [Fact]
    public void DrainingTheFloodFromItsHighest_CountsForHighAndDry()
    {
        (ArcadeSession session, _) = Session();
        BombTileTests.Play(session, TimeSpan.FromSeconds(26.1));

        ConsumableUse used = ConsumableEffects.Apply(session, _pump);

        used.Drained.Should().Be(new WaterChangedEffect(3, 0, 3));
        used.Drained!.DrainedFromTheHighest.Should().BeTrue();
        ArcadeEvents.ForConsumable(used).Should().Equal(new ArcadeCounterEvent(ArcadeEvents.TopRowDrains, CounterKind.Total, 1));
    }

    [Fact]
    public void Pump_DrainsAllTheWater_AndOnADryBoardIsRefusedAndKept()
    {
        (ArcadeSession session, _) = Session();
        ConsumableUse dry = ConsumableEffects.Apply(session, _pump);
        BombTileTests.Play(session, TimeSpan.FromSeconds(14.1));

        ConsumableUse used = ConsumableEffects.Apply(session, _pump);

        dry.Status.Should().Be(ConsumableUseStatus.NothingToClear);
        dry.IsUsed.Should().BeFalse();
        used.Status.Should().Be(ConsumableUseStatus.Used);
        used.Drained.Should().Be(new WaterChangedEffect(2, 0, 3));
        session.Board.WaterRows.Should().Be(0);
    }

    [Fact]
    public void APearl_Adds8s()
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["TAV"]);
        var session = new ArcadeSession(ArcadeSessionTests.Level(timer: 60, spawns: [new(PearlModifier.ModifierId, 1.0, 1)]), new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0)));

        result.Effects.Select(effect => effect.Effect).Should().Equal(new TimeChangeEffect(TimeSpan.FromSeconds(8)));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(68));
    }

    // The path of a word spelled by the board's tiles above the water (the first found, by a search from each square).
    private static TilePosition[] Path(ArcadeSession session, string word)
    {
        ArcadeBoard board = session.Board;
        foreach (TilePosition start in board.Positions)
        {
            if (Walk(board, word, [start]) is { } path)
            {
                return path;
            }
        }

        throw new InvalidOperationException($"{word} isn't on the board.");
    }

    private static TilePosition[]? Walk(ArcadeBoard board, string word, List<TilePosition> path)
    {
        string spelled = string.Concat(path.Select(square => board.TileAt(square).Face));
        if (!path.All(board.CanTrace) || !word.StartsWith(spelled, StringComparison.Ordinal))
        {
            return null;
        }

        if (spelled == word)
        {
            return [.. path];
        }

        foreach (TilePosition next in board.NeighborsOf(path[^1]).Where(square => !path.Contains(square)))
        {
            if (Walk(board, word, [.. path, next]) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(int floodSeconds = 36, string[]? words = null)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words ?? []);
        ArcadeTuning tuning = ArcadeTuning.Shipped with { Weather = ArcadeTuning.Shipped.Weather with { FloodTime = TimeSpan.FromSeconds(floodSeconds) } };
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90) with { Tuning = tuning, Weather = [new(WeatherKind.Flood, TimeSpan.FromSeconds(2))] };
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }
}
