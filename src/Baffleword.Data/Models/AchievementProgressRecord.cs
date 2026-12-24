// <copyright file="AchievementProgressRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

/// <summary>
/// A persisted progress counter for an achievement or an event it counts.
/// </summary>
/// <param name="Id">The counter's string ID.</param>
/// <param name="Counter">The current count.</param>
/// <param name="UpdatedAt">When the counter last changed, or <see langword="null"/> if never recorded.</param>
public sealed record AchievementProgressRecord(string Id, long Counter, DateTime? UpdatedAt);
