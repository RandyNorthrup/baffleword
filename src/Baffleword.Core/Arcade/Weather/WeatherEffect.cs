// <copyright file="WeatherEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A change an event makes to the board: a modifier placed, a face turned, the water risen.
/// </summary>
/// <param name="Kind">The event.</param>
/// <param name="Effect">The change.</param>
public sealed record WeatherEffect(WeatherKind Kind, ModifierEffect Effect);
