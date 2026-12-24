// <copyright file="ShopEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The economy's <c>shop</c> numbers, as written in <c>arcade.json</c>.
/// </summary>
internal sealed record ShopEntry
{
    /// <summary>Gets how many consumables the shop offers.</summary>
    public int Stock { get; init; }

    /// <summary>Gets the deal's discount, in percent.</summary>
    public int DealPercentOff { get; init; }

    /// <summary>Gets the coins a deal's price is rounded to.</summary>
    public int DealRounding { get; init; }
}
