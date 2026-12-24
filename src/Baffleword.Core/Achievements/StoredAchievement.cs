// <copyright file="StoredAchievement.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// A stored achievement row.
/// </summary>
/// <param name="Id">The numeric ID.</param>
/// <param name="Key">The string key, or <see langword="null"/> for a row written before keys existed.</param>
/// <param name="IsUnlocked">Whether the achievement is unlocked.</param>
/// <param name="UnlockedAt">When it was unlocked (UTC), if it is.</param>
public sealed record StoredAchievement(int Id, string? Key, bool IsUnlocked, DateTime? UnlockedAt);
