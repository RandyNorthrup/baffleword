// <copyright file="MathScore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

/// <summary>A local Tournament score.</summary>
/// <param name="Rank">Rank in this board size and math mode.</param>
/// <param name="Score">Points including any clear bonus.</param>
/// <param name="Goals">Number of goals found and available.</param>
/// <param name="Longest">Longest path in tiles.</param>
/// <param name="Day">Local date of the round.</param>
public sealed record MathScore(int Rank, int Score, string Goals, int Longest, DateOnly Day);
