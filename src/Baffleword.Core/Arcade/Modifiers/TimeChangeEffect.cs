// <copyright file="TimeChangeEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Adds play time to the timer, or takes it away when negative. The timer never goes below zero or above its maximum.
/// </summary>
/// <param name="Amount">The time to add; negative takes time away.</param>
public sealed record TimeChangeEffect(TimeSpan Amount) : ModifierEffect;
