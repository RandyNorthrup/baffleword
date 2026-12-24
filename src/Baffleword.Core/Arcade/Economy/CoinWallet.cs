// <copyright file="CoinWallet.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The player's Arcade coins: what they hold, and everything earned and spent. The coins never go below zero: a spend
/// the wallet can't cover is refused, and nothing is taken.
/// </summary>
public sealed class CoinWallet
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CoinWallet"/> class.
    /// </summary>
    /// <param name="coins">The coins held.</param>
    /// <param name="totalEarned">Every coin earned so far.</param>
    /// <param name="totalSpent">Every coin spent so far.</param>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    public CoinWallet(int coins, long totalEarned = 0, long totalSpent = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(coins);
        ArgumentOutOfRangeException.ThrowIfNegative(totalEarned);
        ArgumentOutOfRangeException.ThrowIfNegative(totalSpent);
        Coins = coins;
        TotalEarned = totalEarned;
        TotalSpent = totalSpent;
    }

    /// <summary>Gets the coins held.</summary>
    public int Coins { get; private set; }

    /// <summary>Gets every coin earned.</summary>
    public long TotalEarned { get; private set; }

    /// <summary>Gets every coin spent.</summary>
    public long TotalSpent { get; private set; }

    /// <summary>
    /// Adds earned coins (the wallet holds at most <see cref="int.MaxValue"/>).
    /// </summary>
    /// <param name="coins">The coins earned.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="coins"/> is negative.</exception>
    public void Earn(int coins)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(coins);
        Coins = (int)Math.Min(int.MaxValue, (long)Coins + coins);
        TotalEarned += coins;
    }

    /// <summary>
    /// Gets a value indicating whether the wallet can pay a price.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <returns><see langword="true"/> when the coins cover it.</returns>
    public bool CanAfford(int price) => price >= 0 && price <= Coins;

    /// <summary>
    /// Pays a price when the coins cover it.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <returns><see langword="true"/> when it was paid; otherwise nothing changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="price"/> is negative.</exception>
    public bool TrySpend(int price)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        if (price > Coins)
        {
            return false;
        }

        Coins -= price;
        TotalSpent += price;
        return true;
    }
}
