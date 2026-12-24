// <copyright file="CoinWalletTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// Coins. A cleared level earns 10 coins per star on every play (a failed one earns none), an Endless run one
/// coin per 500 points, and tile modifiers' coins are added to both; a new wallet holds the catalog's 100 coins; spending
/// what the wallet can't cover is refused with nothing taken, so the coins never go below zero.
/// </summary>
public sealed class CoinWalletTests
{
    private static readonly ArcadeEconomy _economy = ArcadeEconomy.Shipped;

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 10)]
    [InlineData(3, 0, 30)]
    [InlineData(3, 7, 37)]
    [InlineData(0, 7, 7)]
    public void ALevel_EarnsTenCoinsPerStarWhenCleared_PlusItsTilesCoins(int stars, int tileCoins, int expected)
    {
        var result = new ArcadeLevelResult { WorldId = "meadow", Level = 1, Score = 1000, Stars = stars, CoinsEarned = tileCoins };

        _economy.CoinsForLevel(result).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(499, 0, 0)]
    [InlineData(500, 0, 1)]
    [InlineData(12_345, 0, 24)]
    [InlineData(12_345, 3, 27)]
    public void AnEndlessRun_EarnsACoinPer500Points_PlusItsTilesCoins(int score, int tileCoins, int expected) =>
        _economy.CoinsForEndless(score, tileCoins).Should().Be(expected);

    [Fact]
    public void TheShippedEconomy_StartsANewWalletWith100Coins()
    {
        (_economy.StartingCoins, _economy.CoinsPerStar, _economy.EndlessPointsPerCoin).Should().Be((100, 10, 500));
    }

    [Fact]
    public void Spending_TakesTheCoins_AndARefusedSpend_TakesNothing()
    {
        var wallet = new CoinWallet(100);

        wallet.TrySpend(60).Should().BeTrue();
        wallet.TrySpend(41).Should().BeFalse("only 40 coins are left");
        wallet.Coins.Should().Be(40, "a refused spend takes nothing");
        wallet.TrySpend(40).Should().BeTrue();
        wallet.Coins.Should().Be(0);
        wallet.CanAfford(1).Should().BeFalse();
        wallet.TrySpend(0).Should().BeTrue("a free item needs no coins");
        (wallet.TotalEarned, wallet.TotalSpent).Should().Be((0L, 100L));
    }

    [Fact]
    public void Earning_AddsToTheCoinsAndTheTotal_AndNeverOverflows()
    {
        var wallet = new CoinWallet(int.MaxValue - 5, totalEarned: 10);

        wallet.Earn(30);

        wallet.Coins.Should().Be(int.MaxValue);
        wallet.TotalEarned.Should().Be(40);
    }

    [Fact]
    public void NegativeAmounts_AreRefused()
    {
        FluentActions.Invoking(() => new CoinWallet(-1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new CoinWallet(5).Earn(-1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new CoinWallet(5).TrySpend(-1)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
