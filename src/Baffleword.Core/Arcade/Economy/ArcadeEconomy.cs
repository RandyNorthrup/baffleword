// <copyright file="ArcadeEconomy.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// The Arcade's economy, read from the catalog's <c>economy</c> section: what coins are earned for, what a new wallet
/// holds, how much of a consumable the bank keeps, how many slots a level takes, the shop's stock and deal, and the
/// consumables with their prices. Every number is data, so tuning it needs no new code.
/// </summary>
public sealed record ArcadeEconomy
{
    /// <summary>Gets the shipped economy.</summary>
    public static ArcadeEconomy Shipped => ArcadeCatalog.Default.Economy;

    /// <summary>Gets the coins a new wallet holds.</summary>
    public required int StartingCoins { get; init; }

    /// <summary>Gets the coins a cleared level earns per star, on every play.</summary>
    public required int CoinsPerStar { get; init; }

    /// <summary>Gets the Endless points that earn one coin.</summary>
    public required int EndlessPointsPerCoin { get; init; }

    /// <summary>Gets the most of one consumable the bank holds.</summary>
    public required int StackCap { get; init; }

    /// <summary>Gets the consumable slots a level takes (keys 1 to this).</summary>
    public required int LoadoutSlots { get; init; }

    /// <summary>Gets how many consumables the shop offers between levels.</summary>
    public required int ShopStock { get; init; }

    /// <summary>Gets the deal's discount, in percent.</summary>
    public required int DealPercentOff { get; init; }

    /// <summary>Gets the coins a deal's price is rounded to.</summary>
    public required int DealRounding { get; init; }

    /// <summary>Gets the consumables, in catalog order.</summary>
    public required IReadOnlyList<ConsumableDefinition> Consumables { get; init; }

    /// <summary>
    /// Gets the Continue's Extra Life (a bank item, never in a loadout, the shop selling it beside its stock), or
    /// <see langword="null"/> when the catalog offers none.
    /// </summary>
    public ConsumableDefinition? ExtraLife { get; init; }

    /// <summary>Gets the coins a boss's first defeat pays.</summary>
    public int BossLootCoins { get; init; }

    /// <summary>Gets the Extra Lives a boss's first defeat adds to the bank.</summary>
    public int BossLootExtraLives { get; init; }

    /// <summary>
    /// Finds a consumable.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="consumable">The consumable, when there is one.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public bool TryFind(string? id, [NotNullWhen(true)] out ConsumableDefinition? consumable)
    {
        consumable = id is null ? null : Consumables.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal));
        if (consumable is null && ExtraLife is { } life && string.Equals(life.Id, id, StringComparison.Ordinal))
        {
            consumable = life;
        }

        return consumable is not null;
    }

    /// <summary>
    /// Gets a consumable.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <returns>The consumable.</returns>
    /// <exception cref="KeyNotFoundException">The economy has no consumable with that id.</exception>
    public ConsumableDefinition Get(string id) =>
        TryFind(id, out ConsumableDefinition? consumable) ? consumable : throw new KeyNotFoundException($"No consumable has the id '{id}'.");

    /// <summary>
    /// Gets the coins a level earns: its stars' worth when it was cleared, plus whatever its tile modifiers awarded.
    /// </summary>
    /// <param name="result">The level's result.</param>
    /// <returns>The coins.</returns>
    public int CoinsForLevel(ArcadeLevelResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return (result.Cleared ? result.Stars * CoinsPerStar : 0) + Math.Max(0, result.CoinsEarned) + (result.FirstBossDefeat ? BossLootCoins : 0);
    }

    /// <summary>
    /// Gets the coins an Endless run earns: one per <see cref="EndlessPointsPerCoin"/> points, plus whatever its tile
    /// modifiers awarded.
    /// </summary>
    /// <param name="score">The run's score.</param>
    /// <param name="modifierCoins">The coins its tile modifiers awarded.</param>
    /// <returns>The coins.</returns>
    public int CoinsForEndless(int score, int modifierCoins) => (Math.Max(0, score) / EndlessPointsPerCoin) + Math.Max(0, modifierCoins);

    /// <summary>
    /// Gets a deal's price: <see cref="DealPercentOff"/> off, rounded to the nearest <see cref="DealRounding"/> coins
    /// (halves up), never below one rounding step.
    /// </summary>
    /// <param name="price">The full price.</param>
    /// <returns>The deal price.</returns>
    public int DealPrice(int price)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(price);

        // In hundredths of a coin, so the rounding is exact.
        long discounted = (long)price * (100 - DealPercentOff);
        long step = DealRounding * 100L;
        long rounded = (discounted + (step / 2)) / step * DealRounding;
        return (int)Math.Max(DealRounding, rounded);
    }
}
