// <copyright file="ArcadeShopOfferViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// A shop offer the wallet can't pay or the bank can't take shows the reason (a full bank
/// first, as a purchase is refused), and a screen reader hears it too; its button stays enabled and answers with the
/// full reason. One that can be bought shows no reason.
/// </summary>
public sealed class ArcadeShopOfferViewModelTests
{
    private static readonly ConsumableDefinition _hint = ArcadeEconomy.Shipped.Get("hint");

    [Fact]
    public void AnOfferThatCanBeBought_ShowsNoReason()
    {
        ArcadeShopOfferViewModel offer = Offer();

        offer.Refresh(new CoinWallet(_hint.Price), new ConsumableBank(5));

        (offer.CanBuy, offer.CantBuyReason).Should().Be((true, string.Empty));
        offer.SpokenName.Should().EndWith("You have 0.");
    }

    [Fact]
    public void AnOfferTheWalletCantPay_SaysNotEnoughCoins()
    {
        ArcadeShopOfferViewModel offer = Offer();

        offer.Refresh(new CoinWallet(_hint.Price - 1), new ConsumableBank(5));

        (offer.CanBuy, offer.CantBuyReason).Should().Be((false, "Not enough coins"));
        offer.SpokenName.Should().EndWith("You have 0. Not enough coins.");
    }

    [Fact]
    public void AnOfferTheBankCantTake_SaysTheBankIsFull_BeforeTheCoins()
    {
        ArcadeShopOfferViewModel offer = Offer();
        var full = new ConsumableBank(2, [new(_hint.Id, 2)]);

        offer.Refresh(new CoinWallet(0), full);

        (offer.CanBuy, offer.CantBuyReason).Should().Be((false, "Your bank is full"));
        offer.Refresh(new CoinWallet(1000), new ConsumableBank(2, [new(_hint.Id, 1)]));
        (offer.CanBuy, offer.CantBuyReason).Should().Be((true, string.Empty), "the reason goes once the bank has room");
    }

    [Fact]
    public void AnUnbuyableOffersButton_StaysEnabled_AndAnswers()
    {
        int bought = 0;
        var offer = new ArcadeShopOfferViewModel(new ShopOffer(_hint, _hint.Price, IsDeal: false), _ => bought++);
        offer.Refresh(new CoinWallet(0), new ConsumableBank(5));

        offer.BuyCommand.CanExecute(null).Should().BeTrue();
        offer.BuyCommand.Execute(null);

        bought.Should().Be(1, "the shop answers with the full reason");
    }

    private static ArcadeShopOfferViewModel Offer() => new(new ShopOffer(_hint, _hint.Price, IsDeal: false), _ => { });
}
