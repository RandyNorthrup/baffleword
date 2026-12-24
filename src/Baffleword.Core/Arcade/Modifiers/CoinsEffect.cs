// <copyright file="CoinsEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Awards coins during play; the session counts them (<see cref="ArcadeSession.CoinsEarned"/>) for the wallet.
/// </summary>
/// <param name="Coins">The coins awarded; never negative.</param>
public sealed record CoinsEffect(int Coins) : ModifierEffect;
