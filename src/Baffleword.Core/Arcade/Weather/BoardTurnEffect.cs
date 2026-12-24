// <copyright file="BoardTurnEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The board turns a quarter turn clockwise (a board-turn event as it plays): every tile moves with its modifier, its
/// letter upright. Anchor keeps it off the board while it holds.
/// </summary>
public sealed record BoardTurnEffect : ModifierEventEffect;
