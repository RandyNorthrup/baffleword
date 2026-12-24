// <copyright file="ShopOffer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One consumable the shop offers, at its price; the deal is offered below its full price.
/// </summary>
/// <param name="Consumable">The consumable.</param>
/// <param name="Price">The price in coins.</param>
/// <param name="IsDeal">Whether it is the shop's deal.</param>
public sealed record ShopOffer(ConsumableDefinition Consumable, int Price, bool IsDeal);
