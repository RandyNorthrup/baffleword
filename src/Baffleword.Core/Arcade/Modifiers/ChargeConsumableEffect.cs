// <copyright file="ChargeConsumableEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One more of a random consumable in the bank (the Gem tile). The session hands it to its
/// <see cref="IConsumableCharger"/>, which picks the consumable with <paramref name="Draw"/>; it reports
/// <see cref="ConsumableChargedEffect"/> when one was charged, or <see cref="CoinsEffect"/> when every stack was full.
/// </summary>
/// <param name="Draw">The draw that picks the consumable, from 0 (inclusive) to 1 (exclusive).</param>
public sealed record ChargeConsumableEffect(double Draw) : ModifierEffect;
