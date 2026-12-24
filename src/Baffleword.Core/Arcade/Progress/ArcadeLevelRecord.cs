// <copyright file="ArcadeLevelRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A Level Run level's saved progress: its best stars and score over every play, how often it was played and
/// cleared, and when it was first cleared.
/// </summary>
/// <param name="WorldId">The world's id.</param>
/// <param name="Level">The level's number in its world.</param>
/// <param name="BestStars">The most stars earned, 0 to 3.</param>
/// <param name="BestScore">The best score.</param>
/// <param name="Plays">How many times the level was played to its end.</param>
/// <param name="Clears">How many of those plays cleared it.</param>
/// <param name="FirstClearedAtUtc">When it was first cleared, in UTC; <see langword="null"/> while it never was.</param>
public sealed record ArcadeLevelRecord(string WorldId, int Level, int BestStars, int BestScore, int Plays, int Clears, DateTime? FirstClearedAtUtc);
