// <copyright file="ArcadeCounterEvent.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Achievements;

/// <summary>
/// One change to an achievement counter that arcade play makes (<see cref="ArcadeEvents"/>).
/// </summary>
/// <param name="CounterId">The achievement catalog's counter id, such as <c>arcade.levels-cleared</c>.</param>
/// <param name="Kind">
/// <see cref="CounterKind.Total"/> to add <paramref name="Value"/> to a running total, or <see cref="CounterKind.Best"/>
/// to offer it as a new best.
/// </param>
/// <param name="Value">The amount to add, or the value to offer as a best.</param>
public sealed record ArcadeCounterEvent(string CounterId, CounterKind Kind, long Value);
