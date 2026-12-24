// <copyright file="BonusTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The Clock, Coin and Gem tiles. Used in a valid word, a Clock adds its time (Endless keeps its maximum), a
/// Coin adds its coins to the level's, and a Gem charges a random consumable the bank can still take, or pays coins when
/// every stack is full. The Gem's draw comes from the session's spread stream, so the same seed and moves give the same
/// consumable: the golden draw is the first double of "ARCSPRED" on seed 42 (0.7248961424066234), from an independent
/// port in Python. The board is seed 42's deal,
/// T P S W / V A N E / I N N E / U P M D; a spawn chance of 1 puts the tile on the first square, T.
/// </summary>
public sealed class BonusTileTests
{
    private const double GoldenSpreadDraw = 0.7248961424066234;

    private static readonly TilePosition[] _tan = ArcadeSessionTests.Path((0, 0), (1, 1), (1, 2));

    [Fact]
    public void AClock_AddsItsTime_ToTheLevelsClock()
    {
        (ArcadeSession session, _) = Session(ClockModifier.ModifierId);

        ArcadeWordResult result = session.Submit(_tan);

        result.Effects.Should().ContainSingle().Which.Should().Be(
            new AppliedModifierEffect(new TilePosition(0, 0), ClockModifier.ModifierId, ModifierTrigger.Used, new TimeChangeEffect(TimeSpan.FromSeconds(5)), Applied: true));
        result.TimeAdded.Should().Be(TimeSpan.FromSeconds(5));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(65));
    }

    [Fact]
    public void AClock_InEndless_NeverTakesTheClockPastItsMaximum()
    {
        var dictionary = Words("TAN");
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless) with
        {
            Spawns = [new(ClockModifier.ModifierId, 1.0, 1)],
            WaveSpawns = [],
            MinimumWords = 0,
            StartTime = TimeSpan.FromSeconds(88),
        };
        var session = new ArcadeSession(rules, new BoardSeed(42), dictionary, Solver(dictionary));

        ArcadeWordResult result = session.Submit(_tan);

        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(90), "Endless's clock holds 90 seconds at most");
        result.TimeAdded.Should().Be(TimeSpan.FromSeconds(2), "the Clock found room for 2 of its 5 seconds and the word's own time none");
    }

    [Fact]
    public void ACoin_AddsItsCoins_ToTheLevels()
    {
        (ArcadeSession session, _) = Session(CoinModifier.ModifierId);

        ArcadeWordResult result = session.Submit(_tan);

        result.Effects.Select(effect => effect.Effect).Should().Equal(new CoinsEffect(10));
        session.CoinsEarned.Should().Be(10);
    }

    [Fact]
    public void AGem_ChargesTheConsumableItsDrawPicks_OnTheSpreadStream()
    {
        var charger = new RecordingCharger("torch");
        (ArcadeSession session, _) = Session(GemModifier.ModifierId, charger);

        ArcadeWordResult result = session.Submit(_tan);

        charger.Draws.Should().Equal(GoldenSpreadDraw);
        result.Effects.Should().ContainSingle().Which.Should().Be(
            new AppliedModifierEffect(new TilePosition(0, 0), GemModifier.ModifierId, ModifierTrigger.Used, new ConsumableChargedEffect("torch"), Applied: true));
        session.CoinsEarned.Should().Be(0);
    }

    [Fact]
    public void AGem_OnAFullBank_PaysItsCoinsInstead()
    {
        (ArcadeSession session, _) = Session(GemModifier.ModifierId, new RecordingCharger(null));

        ArcadeWordResult result = session.Submit(_tan);

        result.Effects.Select(effect => effect.Effect).Should().Equal(new CoinsEffect(25));
        session.CoinsEarned.Should().Be(25);
    }

    [Fact]
    public void TheSameSeedAndMoves_ChargeTheSameConsumable()
    {
        static string? Play()
        {
            ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
            var bank = new ConsumableBank(economy.StackCap);
            var charger = new BankCharger(economy, bank);
            (ArcadeSession session, _) = Session(GemModifier.ModifierId, charger);
            session.Submit(_tan);
            return bank.Counts.Keys.SingleOrDefault();
        }

        Play().Should().Be("lightning-rod", "the fixed draw selects the same stack from the first-release inventory").And.Be(Play());
    }

    [Theory]
    [InlineData(GoldenSpreadDraw, new string[0], "lightning-rod")]
    [InlineData(GoldenSpreadDraw, new[] { "slow-mo", "hint" }, "lantern")]
    [InlineData(0.0, new[] { "slow-mo" }, "clock-freeze")]
    [InlineData(0.9999999, new string[0], "vacuum")]
    public void GemCharge_PicksAmongTheStacksTheBankCanTake_InTheCatalogsOrder(double draw, string[] full, string expected)
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        var bank = new ConsumableBank(economy.StackCap, full.Select(id => KeyValuePair.Create(id, economy.StackCap)));

        GemCharge.Pick(economy, bank, draw).Should().Be(expected);
    }

    [Fact]
    public void GemCharge_FindsNothing_WhenEveryStackIsFull()
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        var bank = new ConsumableBank(economy.StackCap, economy.Consumables.Select(item => KeyValuePair.Create(item.Id, economy.StackCap)));

        GemCharge.Pick(economy, bank, 0.5).Should().BeNull();
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(string modifier, IConsumableCharger? charger = null)
    {
        TrieDictionaryProvider dictionary = Words("TAN");
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(modifier, 1.0, 1)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, Solver(dictionary), charger: charger), dictionary);
    }

    private static TrieDictionaryProvider Words(params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        return dictionary;
    }

    private static BoardSolver Solver(TrieDictionaryProvider dictionary) => new(dictionary, NullLogger<BoardSolver>.Instance);

    private sealed class RecordingCharger(string? charges) : IConsumableCharger
    {
        public List<double> Draws { get; } = [];

        public string? TryCharge(double draw)
        {
            Draws.Add(draw);
            return charges;
        }
    }

    private sealed class BankCharger(ArcadeEconomy economy, ConsumableBank bank) : IConsumableCharger
    {
        public string? TryCharge(double draw) => GemCharge.Pick(economy, bank, draw) is { } id && bank.TryAdd(id) ? id : null;
    }
}
