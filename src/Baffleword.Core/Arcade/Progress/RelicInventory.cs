// <copyright file="RelicInventory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Spendable keepsakes and the permanent trail finishes already crafted.</summary>
/// <param name="Available">Unspent relic totals.</param>
/// <param name="Owned">Purchased style ids.</param>
public sealed record RelicInventory(IReadOnlyDictionary<string, int> Available, IReadOnlySet<string> Owned);
