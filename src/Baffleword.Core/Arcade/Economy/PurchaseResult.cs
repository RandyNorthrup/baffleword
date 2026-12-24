// <copyright file="PurchaseResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a purchase did, with the line the shop shows for it.
/// </summary>
/// <param name="Status">How it ended.</param>
/// <param name="Offer">The offer.</param>
/// <param name="Message">The line to show: what was bought, or why it wasn't.</param>
public sealed record PurchaseResult(PurchaseStatus Status, ShopOffer Offer, string Message)
{
    /// <summary>Gets a value indicating whether the consumable was bought.</summary>
    public bool IsBought => Status == PurchaseStatus.Bought;
}
