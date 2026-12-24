// <copyright file="AchievementRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

using Baffleword.Core.Models;

/// <summary>
/// A stored achievement row with its string key.
/// </summary>
/// <param name="Achievement">The achievement and its unlock state.</param>
/// <param name="Key">The string ID (for example a Steam achievement API name), or <see langword="null"/> when none is assigned yet.</param>
public sealed record AchievementRecord(Achievement Achievement, string? Key);
