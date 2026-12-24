// <copyright file="ArcadeEconomyReader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using System.Text.RegularExpressions;
using Baffleword.Core.Arcade.Json;

/// <summary>
/// Reads and checks the catalog's <c>economy</c> section, naming every problem it finds (as the rest of the catalog's
/// reader does) instead of stopping at the first.
/// </summary>
internal static partial class ArcadeEconomyReader
{
    /// <summary>The most consumable slots a level can take (keys 1 to 9).</summary>
    public const int MostLoadoutSlots = 9;

    /// <summary>The longest a consumable's effect may last, in seconds.</summary>
    public const double LongestEffectSeconds = 600;

    private const string Place = "Economy";

    private static readonly Dictionary<string, ConsumableKind> _effects = new(StringComparer.Ordinal)
    {
        ["slowMo"] = ConsumableKind.SlowMo,
        ["clockFreeze"] = ConsumableKind.ClockFreeze,
        ["addTime"] = ConsumableKind.AddTime,
        ["shake"] = ConsumableKind.Shake,
        ["hint"] = ConsumableKind.Hint,
        ["meltIce"] = ConsumableKind.MeltIce,
        ["cutVines"] = ConsumableKind.CutVines,
        ["defuse"] = ConsumableKind.DefuseBombs,
        ["pump"] = ConsumableKind.DrainWater,
        ["anchor"] = ConsumableKind.Anchor,
        ["wild"] = ConsumableKind.Wild,
        ["swap"] = ConsumableKind.Swap,
        ["hammer"] = ConsumableKind.Hammer,
        ["lightningRod"] = ConsumableKind.LightningRod,
        ["lantern"] = ConsumableKind.Lantern,
        ["remote"] = ConsumableKind.Remote,
        ["shield"] = ConsumableKind.Shield,
        ["brace"] = ConsumableKind.Brace,
        ["vacuum"] = ConsumableKind.Vacuum,
        ["extraLife"] = ConsumableKind.ExtraLife,
    };

    /// <summary>
    /// Reads the economy.
    /// </summary>
    /// <param name="entry">The section, or <see langword="null"/> when the catalog has none.</param>
    /// <param name="problems">Receives every problem.</param>
    /// <returns>The economy; meaningful only when no problem was added.</returns>
    public static ArcadeEconomy Read(EconomyEntry? entry, List<string> problems)
    {
        if (entry is null)
        {
            problems.Add("The arcade catalog has no economy section.");
            entry = new EconomyEntry();
        }

        Require(entry.StartingCoins >= 0, $"a new wallet can't hold fewer than 0 coins ({entry.StartingCoins}).", problems);
        Require(entry.CoinsPerStar >= 0, $"a star can't earn fewer than 0 coins ({entry.CoinsPerStar}).", problems);
        Require(entry.EndlessPointsPerCoin >= 1, $"Endless must need at least 1 point per coin, not {entry.EndlessPointsPerCoin}.", problems);
        Require(entry.StackCap >= 1, $"the bank must hold at least 1 of a consumable, not {entry.StackCap}.", problems);
        Require(
            entry.LoadoutSlots is >= 1 and <= MostLoadoutSlots,
            $"a level takes 1 to {MostLoadoutSlots} consumable slots, not {entry.LoadoutSlots}.",
            problems);

        List<ConsumableDefinition> consumables = ReadConsumables(entry.Consumables, problems);
        Require(consumables.All(consumable => consumable.Kind != ConsumableKind.ExtraLife), $"the Extra Life is the economy's own entry, not a loadout consumable.", problems);
        ConsumableDefinition? extraLife = entry.ExtraLife is { } life ? ReadConsumables([life], problems).FirstOrDefault() : null;
        Require(extraLife is null || extraLife.Kind == ConsumableKind.ExtraLife, $"the Extra Life's effect must be extraLife.", problems);
        Require(extraLife is null || consumables.All(consumable => consumable.Id != extraLife.Id), $"the Extra Life's id is a consumable's too.", problems);
        BossLootEntry loot = entry.BossLoot ?? new BossLootEntry();
        Require(loot.Coins >= 0 && loot.ExtraLives >= 0 && (loot.ExtraLives == 0 || extraLife is not null), $"a boss's loot pays 0 or more coins and Extra Lives, and Extra Lives only when the catalog has one.", problems);
        ShopEntry shop = entry.Shop ?? new ShopEntry();
        if (entry.Shop is null)
        {
            problems.Add($"{Place}: the shop's numbers are missing.");
        }

        Require(
            shop.Stock >= 1 && shop.Stock <= Math.Max(1, consumables.Count),
            $"the shop must offer from 1 to {Math.Max(1, consumables.Count)} consumables, not {shop.Stock}.",
            problems);
        Require(shop.DealPercentOff is >= 0 and < 100, $"the deal's discount must be from 0 to 99 percent, not {shop.DealPercentOff}.", problems);
        Require(shop.DealRounding >= 1, $"a deal's price must round to at least 1 coin, not {shop.DealRounding}.", problems);

        return new ArcadeEconomy
        {
            StartingCoins = entry.StartingCoins,
            CoinsPerStar = entry.CoinsPerStar,
            EndlessPointsPerCoin = Math.Max(1, entry.EndlessPointsPerCoin),
            StackCap = entry.StackCap,
            LoadoutSlots = entry.LoadoutSlots,
            ShopStock = shop.Stock,
            DealPercentOff = shop.DealPercentOff,
            DealRounding = Math.Max(1, shop.DealRounding),
            Consumables = consumables,
            ExtraLife = extraLife,
            BossLootCoins = loot.Coins,
            BossLootExtraLives = loot.ExtraLives,
        };
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex IconPattern();

    private static List<ConsumableDefinition> ReadConsumables(IReadOnlyList<ConsumableEntry>? entries, List<string> problems)
    {
        if (entries is not { Count: > 0 })
        {
            problems.Add($"{Place}: there are no consumables.");
            return [];
        }

        var consumables = new List<ConsumableDefinition>(entries.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            ConsumableEntry entry = entries[i];
            string where = string.Create(CultureInfo.InvariantCulture, $"{Place}: consumable {i + 1} ('{entry.Id}')");
            string id = entry.Id ?? string.Empty;
            if (!IdPattern().IsMatch(id))
            {
                problems.Add($"{where}: the id must be lowercase letters, digits and dashes.");
            }
            else if (!ids.Add(id))
            {
                problems.Add($"{Place}: two consumables have the id '{id}'.");
            }

            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                problems.Add($"{where} has no name.");
            }

            if (string.IsNullOrWhiteSpace(entry.Description))
            {
                problems.Add($"{where} has no description.");
            }

            if (entry.Icon is null || !IconPattern().IsMatch(entry.Icon))
            {
                problems.Add($"{where}: the icon must be an asset name of lowercase letters, digits and underscores.");
            }

            if (entry.Price < 1)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the price must be at least 1 coin, not {entry.Price}."));
            }

            if (!_effects.TryGetValue(entry.Effect ?? string.Empty, out ConsumableKind kind))
            {
                problems.Add($"{where}: the effect '{entry.Effect}' is not one of {string.Join(", ", _effects.Keys)}.");
            }
            else if (IsTimed(kind) && !(entry.Seconds > 0 && entry.Seconds <= LongestEffectSeconds))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: a timed effect must last above 0 and up to {LongestEffectSeconds} seconds, not {entry.Seconds}."));
            }
            else if (!IsTimed(kind) && Math.Abs(entry.Seconds) > 0)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: {entry.Effect} takes no time, so its seconds must be 0, not {entry.Seconds}."));
            }

            consumables.Add(new ConsumableDefinition
            {
                Id = id,
                Name = entry.Name ?? string.Empty,
                Kind = kind,
                Duration = IsTimed(kind) && entry.Seconds > 0 && entry.Seconds <= LongestEffectSeconds ? TimeSpan.FromSeconds(entry.Seconds) : TimeSpan.Zero,
                Price = entry.Price,
                Icon = entry.Icon ?? string.Empty,
                Description = entry.Description ?? string.Empty,
            });
        }

        return consumables;
    }

    private static bool IsTimed(ConsumableKind kind) => kind is ConsumableKind.SlowMo or ConsumableKind.ClockFreeze or ConsumableKind.AddTime or ConsumableKind.Anchor or ConsumableKind.ExtraLife;

    private static void Require(bool condition, FormattableString problem, List<string> problems)
    {
        if (!condition)
        {
            problems.Add($"{Place}: " + problem.ToString(CultureInfo.InvariantCulture));
        }
    }
}
