// <copyright file="BossAttack.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One of a boss's attacks, as the catalog gives it.
/// </summary>
/// <param name="Kind">What it does.</param>
/// <param name="Count">How many letters it steals or tiles it strikes (1 when the kind takes no count).</param>
/// <param name="Layers">How many layers of ice a frozen column takes (0 when the kind freezes nothing).</param>
/// <param name="Rows">How many rows it burns (0 when the kind burns nothing).</param>
/// <param name="Columns">How many columns it burns.</param>
public sealed record BossAttack(BossAttackKind Kind, int Count = 1, int Layers = 0, int Rows = 0, int Columns = 0);
