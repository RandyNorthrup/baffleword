// <copyright file="ModifierEventEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// An effect that reports what a modifier did (a bomb defused or exploding, a lightning chain), for the screen and the
/// achievement counters; it changes nothing itself and is always applied.
/// </summary>
public abstract record ModifierEventEffect : ModifierEffect;
