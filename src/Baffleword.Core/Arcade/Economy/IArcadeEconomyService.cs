// <copyright file="IArcadeEconomyService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The player's Arcade economy, saved as it changes: the wallet, the bank and the last loadout. Coins are earned for
/// cleared levels and Endless runs, spent in the shop, and consumables are taken from the bank as they are used.
/// </summary>
public interface IArcadeEconomyService : IConsumableCharger
{
    /// <summary>
    /// Raised after the wallet, the bank or the loadout changed (and was saved), on whichever thread the save finished
    /// on; a screen marshals to its UI thread.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>Gets the economy's rules and prices.</summary>
    ArcadeEconomy Economy { get; }

    /// <summary>Gets the wallet (a new player's until <see cref="LoadAsync"/> has run).</summary>
    CoinWallet Wallet { get; }

    /// <summary>Gets the bank.</summary>
    ConsumableBank Bank { get; }

    /// <summary>Gets the last loadout: an id per slot, or <see langword="null"/> for an empty slot.</summary>
    IReadOnlyList<string?> Loadout { get; }

    /// <summary>
    /// Loads the saved economy, or starts a new player's with the starting coins.
    /// </summary>
    /// <returns>A task that completes once it is loaded.</returns>
    Task LoadAsync();

    /// <summary>
    /// Pays a level's coins (<see cref="ArcadeEconomy.CoinsForLevel"/>) into the wallet and saves.
    /// </summary>
    /// <param name="result">The level's result.</param>
    /// <returns>The coins earned.</returns>
    Task<int> AwardLevelAsync(ArcadeLevelResult result);

    /// <summary>
    /// Pays an Endless run's coins (<see cref="ArcadeEconomy.CoinsForEndless"/>) into the wallet and saves.
    /// </summary>
    /// <param name="score">The run's score.</param>
    /// <param name="modifierCoins">The coins its tile modifiers awarded.</param>
    /// <returns>The coins earned.</returns>
    Task<int> AwardEndlessAsync(int score, int modifierCoins);

    /// <summary>
    /// Buys a shop offer and saves (<see cref="ArcadeShop.Buy"/>); a refused purchase changes and saves nothing.
    /// </summary>
    /// <param name="offer">The offer.</param>
    /// <returns>What happened.</returns>
    Task<PurchaseResult> BuyAsync(ShopOffer offer);

    /// <summary>
    /// Takes one of a consumable from the bank as it is used, and saves.
    /// </summary>
    /// <param name="consumableId">The consumable's id.</param>
    /// <returns><see langword="true"/> when one was taken; <see langword="false"/> when the bank holds none.</returns>
    Task<bool> TakeAsync(string consumableId);

    /// <summary>
    /// Remembers a level's loadout for the next level, and saves.
    /// </summary>
    /// <param name="loadout">An id per slot, or <see langword="null"/> for an empty slot.</param>
    /// <returns>A task that completes once it is saved.</returns>
    Task RememberLoadoutAsync(IReadOnlyList<string?> loadout);

    /// <summary>
    /// Saves the wallet, the bank and the loadout as they are: after a Gem charged the bank
    /// (<see cref="IConsumableCharger.TryCharge"/>), which changes it at once and saves nothing.
    /// </summary>
    /// <returns>A task that completes once it is saved.</returns>
    Task SaveAsync();
}
