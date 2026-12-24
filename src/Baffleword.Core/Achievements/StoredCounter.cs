// <copyright file="StoredCounter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// A stored progress counter.
/// </summary>
/// <param name="Id">The counter ID.</param>
/// <param name="Value">The stored value.</param>
public sealed record StoredCounter(string Id, long Value);
