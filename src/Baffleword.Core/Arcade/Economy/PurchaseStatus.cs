// <copyright file="PurchaseStatus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How a purchase in the shop ended.
/// </summary>
public enum PurchaseStatus
{
    /// <summary>The coins were paid and the consumable went into the bank.</summary>
    Bought,

    /// <summary>The wallet couldn't pay the price; nothing changed.</summary>
    NotEnoughCoins,

    /// <summary>The bank's stack of that consumable is full; nothing changed.</summary>
    StackFull,
}
