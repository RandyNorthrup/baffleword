// <copyright file="ArcadeShop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using Baffleword.Core.Random;

/// <summary>
/// The shop that opens between Level Run levels: a few of the consumables, drawn on the run's seed for the level about
/// to start, one of them the deal; and purchases, paid from the wallet into the bank or refused with the reason.
/// </summary>
/// <remarks>
/// <b>Order of draws</b> (stream <see cref="ArcadeSeeds.ShopStream"/>, opened on the level's seed): the catalog's
/// consumables are shuffled (Fisher-Yates) and the first <see cref="ArcadeEconomy.ShopStock"/> are offered, shown in
/// catalog order; then one draw picks the deal among them (none when the deal's discount is 0). The same run and level
/// always show the same shop.
/// </remarks>
public static class ArcadeShop
{
    /// <summary>
    /// Gets the shop that opens before a level.
    /// </summary>
    /// <param name="runSeed">The run's seed.</param>
    /// <param name="level">The level about to start, from 1.</param>
    /// <param name="economy">The economy.</param>
    /// <param name="upcoming">The remaining chapter stages, when selecting stock for live play.</param>
    /// <returns>The offers, in catalog order.</returns>
    public static IReadOnlyList<ShopOffer> StockFor(BoardSeed runSeed, int level, ArcadeEconomy economy, IReadOnlyList<ArcadeLevelDefinition>? upcoming = null)
    {
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        SeededRandomSource stream = ArcadeSeeds.Open(ArcadeSeeds.LevelSeed(runSeed, level), ArcadeSeeds.ShopStream);
        IReadOnlyList<ConsumableDefinition> pool = economy.Consumables;
        if (upcoming is not null)
        {
            var mechanics = new HashSet<string>(StringComparer.Ordinal);
            foreach (ArcadeLevelDefinition stage in upcoming)
            {
                mechanics.UnionWith(ArcadeMechanics.Of(stage.Spawns, stage.Weather));
                if (stage.Visitor is { } visit)
                {
                    mechanics.Add(visit);
                }

                if (stage.Boss is { } boss)
                {
                    mechanics.UnionWith(ArcadeMechanics.OfBoss(boss));
                    if (boss.Phases.Any(phase => phase.Attacks.Any(attack => attack.Kind == BossAttackKind.Strike)))
                    {
                        // A Lightning Rod draws a boss's strikes as it does a storm's.
                        mechanics.Add(WeatherKinds.IdOf(WeatherKind.Thunderstorm));
                    }
                }
            }

            pool = [.. pool.Where(item => Relevant(item.Kind, mechanics))];
        }

        int[] order = [.. Enumerable.Range(0, pool.Count)];
        stream.Shuffle(order.AsSpan());
        int stock = Math.Min(economy.ShopStock, order.Length);
        int[] chosen = [.. order.Take(stock).Order()];
        int deal = economy.DealPercentOff > 0 && stock > 0 ? stream.NextInt(stock) : -1;
        return [
            .. chosen.Select((index, i) =>
            {
                ConsumableDefinition consumable = pool[index];
                return i == deal
                    ? new ShopOffer(consumable, economy.DealPrice(consumable.Price), IsDeal: true)
                    : new ShopOffer(consumable, consumable.Price, IsDeal: false);
            })
        ];
    }

    /// <summary>
    /// Gets the shop's Extra Life offer: always on sale beside the stock, at its price (the Continue's Extra Life is a bank
    /// item, never in the stock's draw, so the stock is as it was).
    /// </summary>
    /// <param name="economy">The economy.</param>
    /// <returns>The offer, or <see langword="null"/> when the catalog has no Extra Life.</returns>
    public static ShopOffer? ExtraLifeOffer(ArcadeEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        return economy.ExtraLife is { } life ? new ShopOffer(life, life.Price, IsDeal: false) : null;
    }

    /// <summary>
    /// Buys an offer: the price is paid and the consumable goes into the bank, unless the wallet can't pay or the
    /// stack is full, when nothing changes.
    /// </summary>
    /// <param name="offer">The offer.</param>
    /// <param name="wallet">The wallet that pays.</param>
    /// <param name="bank">The bank that keeps it.</param>
    /// <returns>What happened, with the line to show.</returns>
    public static PurchaseResult Buy(ShopOffer offer, CoinWallet wallet, ConsumableBank bank)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(bank);
        string name = offer.Consumable.Name;
        if (bank.IsFull(offer.Consumable.Id))
        {
            return new PurchaseResult(
                PurchaseStatus.StackFull,
                offer,
                string.Create(CultureInfo.InvariantCulture, $"You already hold {bank.StackCap} {name}, the most the bank keeps."));
        }

        if (!wallet.CanAfford(offer.Price))
        {
            return new PurchaseResult(
                PurchaseStatus.NotEnoughCoins,
                offer,
                string.Create(CultureInfo.InvariantCulture, $"{name} costs {offer.Price} coins; you have {wallet.Coins}."));
        }

        wallet.TrySpend(offer.Price);
        bank.TryAdd(offer.Consumable.Id);
        return new PurchaseResult(
            PurchaseStatus.Bought,
            offer,
            string.Create(CultureInfo.InvariantCulture, $"Bought {name} for {offer.Price} coins."));
    }

    private static bool Relevant(ConsumableKind kind, HashSet<string> mechanics) => kind switch
    {
        ConsumableKind.Remote => mechanics.Contains("retro-tv"),
        ConsumableKind.Shield => mechanics.Overlaps(["dragon", "fire-dragon", "ice-dragon", "frost-dragon", "bone-wyrm", "void-dragon", "storm-drake", "meteor-shower"]),
        ConsumableKind.Brace => mechanics.Contains("earthquake"),
        ConsumableKind.Vacuum => mechanics.Overlaps(["sandstorm", "buried-sand", "quicksand", "fog"]),
        ConsumableKind.Lantern => mechanics.Overlaps(["eclipse", "power-surge", "bats", "panther", "fog", "mirage", "curse", "ink"]),
        ConsumableKind.MeltIce => mechanics.Overlaps(["frozen", "blizzard", "frost-dragon", "ice-dragon", "panther"]),
        ConsumableKind.CutVines => mechanics.Overlaps(["vine", "thorn-vine"]),
        ConsumableKind.DrainWater => mechanics.Overlaps(["flood", "monsoon", "riptide"]),
        ConsumableKind.DefuseBombs => mechanics.Contains("bomb"),
        ConsumableKind.LightningRod => mechanics.Contains("thunderstorm"),
        _ => true,
    };
}
