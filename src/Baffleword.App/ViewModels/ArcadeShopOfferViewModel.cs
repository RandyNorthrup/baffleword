// <copyright file="ArcadeShopOfferViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Arcade;

/// <summary>
/// One consumable in the shop between levels: its name, what it does, its price (the deal's below its full price), and
/// how many the bank already holds. Its button always answers: a purchase the wallet can't pay or the bank can't take
/// is refused with the reason. While <see cref="CanBuy"/> is false the offer's button draws the look's Disabled button
/// art but stays enabled, its label at full color, with <see cref="CantBuyReason"/> under its price.
/// </summary>
public sealed class ArcadeShopOfferViewModel : ViewModelBase
{
    private int _held;
    private bool _canBuy;
    private string _cantBuyReason = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeShopOfferViewModel"/> class.
    /// </summary>
    /// <param name="offer">The offer.</param>
    /// <param name="buy">What buying it does.</param>
    public ArcadeShopOfferViewModel(ShopOffer offer, Action<ArcadeShopOfferViewModel> buy)
    {
        ArgumentNullException.ThrowIfNull(buy);
        Offer = offer ?? throw new ArgumentNullException(nameof(offer));
        BuyCommand = new RelayCommand(() => buy(this));
    }

    /// <summary>Gets the offer.</summary>
    public ShopOffer Offer { get; }

    /// <summary>Gets the consumable's name.</summary>
    public string Name => Offer.Consumable.Name;

    /// <summary>Gets what it does.</summary>
    public string Description => Offer.Consumable.Description;

    /// <summary>Gets its icon's asset name.</summary>
    public string Icon => Offer.Consumable.Icon;

    /// <summary>Gets a value indicating whether it is the shop's deal.</summary>
    public bool IsDeal => Offer.IsDeal;

    /// <summary>Gets the price, such as "30 coins".</summary>
    public string PriceText => string.Create(CultureInfo.InvariantCulture, $"{Offer.Price} coins");

    /// <summary>Gets the full price a deal is cut from, such as "was 50"; empty for an offer at its full price.</summary>
    public string FullPriceText => IsDeal ? string.Create(CultureInfo.InvariantCulture, $"was {Offer.Consumable.Price}") : string.Empty;

    /// <summary>Gets how many the bank holds, such as "You have 2".</summary>
    public string HeldText => string.Create(CultureInfo.InvariantCulture, $"You have {_held}");

    /// <summary>Gets the name a screen reader says for the offer's button, with why it can't be bought now.</summary>
    public string SpokenName => string.Create(
        CultureInfo.InvariantCulture,
        $"Buy {Name} for {Offer.Price} coins{(IsDeal ? ", today's deal" : string.Empty)}. {Description} You have {_held}.{(CanBuy ? string.Empty : $" {CantBuyReason}.")}");

    /// <summary>Gets a value indicating whether the wallet can pay for it and the bank has room.</summary>
    public bool CanBuy
    {
        get => _canBuy;
        private set => SetProperty(ref _canBuy, value);
    }

    /// <summary>
    /// Gets why it can't be bought now, in the order a purchase is refused: "Your bank is full", then "Not enough
    /// coins"; empty when it can be.
    /// </summary>
    public string CantBuyReason
    {
        get => _cantBuyReason;
        private set => SetProperty(ref _cantBuyReason, value);
    }

    /// <summary>Gets the command that buys it.</summary>
    public RelayCommand BuyCommand { get; }

    /// <summary>
    /// Refreshes what the wallet and the bank allow.
    /// </summary>
    /// <param name="wallet">The wallet.</param>
    /// <param name="bank">The bank.</param>
    public void Refresh(CoinWallet wallet, ConsumableBank bank)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(bank);
        _held = bank.CountOf(Offer.Consumable.Id);
        bool full = bank.IsFull(Offer.Consumable.Id);
        bool affordable = wallet.CanAfford(Offer.Price);
        CanBuy = affordable && !full;
        CantBuyReason = (full, affordable) switch
        {
            (true, _) => "Your bank is full",
            (_, false) => "Not enough coins",
            _ => string.Empty,
        };
        OnPropertyChanged(nameof(HeldText));
        OnPropertyChanged(nameof(SpokenName));
    }
}
