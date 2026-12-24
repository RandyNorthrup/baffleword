// <copyright file="ConsumableChargedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a <see cref="ChargeConsumableEffect"/> became: one more of a consumable in the bank, for the screen to fly its
/// icon there.
/// </summary>
/// <param name="ConsumableId">The consumable charged.</param>
public sealed record ConsumableChargedEffect(string ConsumableId) : ModifierEffect;
