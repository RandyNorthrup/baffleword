// <copyright file="HighScoreRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

using Baffleword.Core.Models;

/// <summary>
/// A stored high score with the setup it was set under.
/// </summary>
/// <param name="Entry">The score itself; <see cref="HighScoreEntry.GameMode"/> matches <see cref="HighScoreKey.GameMode"/>.</param>
/// <param name="Key">The high-score table the score belongs to.</param>
/// <param name="Seed">The board seed for a seeded round, or <see langword="null"/> for a round on a random board.</param>
public sealed record HighScoreRecord(HighScoreEntry Entry, HighScoreKey Key, string? Seed);
