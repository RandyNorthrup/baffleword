// <copyright file="ArcadeShopTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// The shop between levels. The catalog's economy section holds the five consumables with their prices, the
/// stock of 3 and the deal (40% off, rounded to 5 coins), and a broken section is refused naming every problem. The
/// stock and the deal are drawn on the run's seed for the level (golden values from an independent port), the same run
/// and level always show the same shop, and a purchase is paid into the bank or refused with the reason.
/// </summary>
public sealed class ArcadeShopTests
{
    private static readonly ArcadeEconomy _economy = ArcadeEconomy.Shipped;

    [Fact]
    public void TheShippedEconomy_SellsTheFirstReleaseConsumables_AtTheirPrices()
    {
        _economy.Consumables.Select(item => (item.Id, item.Kind, item.Price, item.Duration.TotalSeconds)).Should().Equal(
            ("slow-mo", ConsumableKind.SlowMo, 60, 15.0),
            ("clock-freeze", ConsumableKind.ClockFreeze, 80, 10.0),
            ("plus-15", ConsumableKind.AddTime, 50, 15.0),
            ("shake", ConsumableKind.Shake, 40, 0.0),
            ("hint", ConsumableKind.Hint, 30, 0.0),
            ("torch", ConsumableKind.MeltIce, 60, 0.0),
            ("shears", ConsumableKind.CutVines, 60, 0.0),
            ("defuse", ConsumableKind.DefuseBombs, 70, 0.0),
            ("pump", ConsumableKind.DrainWater, 70, 0.0),
            ("anchor", ConsumableKind.Anchor, 50, 20.0),
            ("wild", ConsumableKind.Wild, 90, 0.0),
            ("swap", ConsumableKind.Swap, 60, 0.0),
            ("hammer", ConsumableKind.Hammer, 50, 0.0),
            ("lightning-rod", ConsumableKind.LightningRod, 60, 0.0),
            ("lantern", ConsumableKind.Lantern, 55, 0.0),
            ("remote", ConsumableKind.Remote, 50, 0.0),
            ("shield", ConsumableKind.Shield, 65, 0.0),
            ("brace", ConsumableKind.Brace, 48, 0.0),
            ("vacuum", ConsumableKind.Vacuum, 55, 0.0));
        (_economy.StackCap, _economy.LoadoutSlots, _economy.ShopStock, _economy.DealPercentOff, _economy.DealRounding).Should().Be((5, 3, 3, 40, 5));
        _economy.Consumables.Should().AllSatisfy(item => (item.Name.Length > 0 && item.Description.Length > 0 && item.Icon.Length > 0).Should().BeTrue());
    }

    [Theory]
    [InlineData(60, 35)]
    [InlineData(80, 50)]
    [InlineData(50, 30)]
    [InlineData(40, 25)]
    [InlineData(30, 20)]
    [InlineData(5, 5)]
    public void ADeal_Is40PercentOff_RoundedToTheNearest5Coins(int price, int deal) =>
        _economy.DealPrice(price).Should().Be(deal);

    [Theory]
    [InlineData(42UL, 2, new[] { "defuse", "pump", "lantern" }, "pump")]
    [InlineData(42UL, 3, new[] { "shake", "pump", "anchor" }, "anchor")]
    [InlineData(7919UL, 2, new[] { "wild", "swap", "vacuum" }, "vacuum")]
    [InlineData(123456789UL, 10, new[] { "hint", "torch", "vacuum" }, "vacuum")]
    public void TheShopsStockAndDeal_AreDrawnOnTheRunsSeedForTheLevel(ulong seed, int level, string[] offered, string deal)
    {
        IReadOnlyList<ShopOffer> shop = ArcadeShop.StockFor(new BoardSeed(seed), level, _economy);

        shop.Select(offer => offer.Consumable.Id).Should().Equal(offered, $"seed {seed}, level {level}, deal {shop.Single(offer => offer.IsDeal).Consumable.Id}");
        shop.Single(offer => offer.IsDeal).Consumable.Id.Should().Be(deal);
        shop.Should().AllSatisfy(offer => offer.Price.Should().Be(offer.IsDeal ? _economy.DealPrice(offer.Consumable.Price) : offer.Consumable.Price));
        ArcadeShop.StockFor(new BoardSeed(seed), level, _economy).Should().Equal(shop, "the same run and level always show the same shop");
    }

    [Theory]
    [InlineData("thunderbird", new[] { "lightning-rod", "pump" })]
    [InlineData("sphinx", new[] { "vacuum", "lantern" })]
    [InlineData("black-panther", new[] { "shears" })]
    [InlineData("ice-dragon", new[] { "torch" })]
    public void BeforeABoss_TheShopCanStockWhatItsAttacksCallFor(string boss, string[] counters)
    {
        ArcadeLevelDefinition level = ArcadeCatalog.Default.Worlds.SelectMany(world => world.Levels).Single(stage => stage.Boss?.Id == boss);
        string[] seen = [
            .. Enumerable.Range(1, 60)
                .SelectMany(seed => ArcadeShop.StockFor(new BoardSeed((ulong)seed), level.Number, _economy, [level]))
                .Select(offer => offer.Consumable.Id)
                .Distinct(StringComparer.Ordinal)
        ];
        seen.Should().Contain(counters);
    }

    [Fact]
    public void APurchase_IsPaidIntoTheBank()
    {
        var wallet = new CoinWallet(100);
        var bank = new ConsumableBank(5);
        var offer = new ShopOffer(_economy.Get("plus-15"), 30, IsDeal: true);

        PurchaseResult result = ArcadeShop.Buy(offer, wallet, bank);

        result.Status.Should().Be(PurchaseStatus.Bought);
        result.Message.Should().Be("Bought +15 s for 30 coins.");
        wallet.Coins.Should().Be(70);
        bank.CountOf("plus-15").Should().Be(1);
    }

    [Fact]
    public void APurchaseTheWalletCantPay_OrAFullStackCantTake_IsRefusedWithTheReason_AndChangesNothing()
    {
        var poor = new CoinWallet(20);
        var full = new ConsumableBank(5, [new("hint", 5)]);
        var rich = new CoinWallet(500);

        PurchaseResult noCoins = ArcadeShop.Buy(new ShopOffer(_economy.Get("clock-freeze"), 80, IsDeal: false), poor, new ConsumableBank(5));
        PurchaseResult noRoom = ArcadeShop.Buy(new ShopOffer(_economy.Get("hint"), 30, IsDeal: false), rich, full);

        noCoins.Status.Should().Be(PurchaseStatus.NotEnoughCoins);
        noCoins.Message.Should().Be("Clock Freeze costs 80 coins; you have 20.");
        poor.Coins.Should().Be(20);
        noRoom.Status.Should().Be(PurchaseStatus.StackFull);
        noRoom.Message.Should().Be("You already hold 5 Hint, the most the bank keeps.");
        rich.Coins.Should().Be(500, "a refused purchase takes no coins");
        full.CountOf("hint").Should().Be(5);
    }

    [Fact]
    public void ABrokenEconomySection_IsRefused_NamingEveryProblem()
    {
        const string Economy = """
            {
              "startingCoins": -1, "coinsPerStar": 10, "endlessPointsPerCoin": 0, "stackCap": 0, "loadoutSlots": 12,
              "shop": { "stock": 9, "dealPercentOff": 100, "dealRounding": 0 },
              "consumables": [
                { "id": "slow-mo", "name": "Slow-mo", "effect": "slowMo", "seconds": 0, "price": 60, "icon": "slow_mo", "description": "Slow." },
                { "id": "slow-mo", "name": "", "effect": "teleport", "seconds": 0, "price": 0, "icon": "Bad Icon", "description": "" },
                { "id": "hint", "name": "Hint", "effect": "hint", "seconds": 3, "price": 30, "icon": "hint", "description": "Hint." }
              ]
            }
            """;

        Action load = () => ArcadeCatalog.Parse(ArcadeCatalogTests.Catalog(ArcadeCatalogTests.ValidWorld, ArcadeCatalogTests.ValidEndless, economy: Economy), ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().ContainAll(
            "Economy: a new wallet can't hold fewer than 0 coins (-1)",
            "Economy: Endless must need at least 1 point per coin, not 0",
            "Economy: the bank must hold at least 1 of a consumable, not 0",
            "Economy: a level takes 1 to 9 consumable slots, not 12",
            "Economy: the shop must offer from 1 to 3 consumables, not 9",
            "Economy: the deal's discount must be from 0 to 99 percent, not 100",
            "Economy: a deal's price must round to at least 1 coin, not 0",
            "consumable 1 ('slow-mo'): a timed effect must last above 0 and up to 600 seconds, not 0",
            "Economy: two consumables have the id 'slow-mo'",
            "consumable 2 ('slow-mo') has no name",
            "consumable 2 ('slow-mo') has no description",
            "consumable 2 ('slow-mo'): the icon must be an asset name",
            "consumable 2 ('slow-mo'): the price must be at least 1 coin, not 0",
            "consumable 2 ('slow-mo'): the effect 'teleport' is not one of slowMo, clockFreeze, addTime, shake, hint",
            "consumable 3 ('hint'): hint takes no time, so its seconds must be 0, not 3");
    }

    [Fact]
    public void ACatalogWithoutAnEconomy_IsRefused()
    {
        Action load = () => ArcadeCatalog.Parse(ArcadeCatalogTests.Catalog(ArcadeCatalogTests.ValidWorld, ArcadeCatalogTests.ValidEndless, economy: null), ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("The arcade catalog has no economy section.");
    }
}
