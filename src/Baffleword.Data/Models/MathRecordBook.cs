// <copyright file="MathRecordBook.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

/// <summary>Finished rounds in one mode and size, including separate Tournament standings.</summary>
/// <param name="Rounds">Rounds finished.</param>
/// <param name="Best">Best score across styles.</param>
/// <param name="Percent">Percentage of goals reached.</param>
/// <param name="Longest">Longest scoring path in tiles.</param>
/// <param name="Leaders">Tournament scores in rank order.</param>
public sealed record MathRecordBook(long Rounds, long Best, long Percent, long Longest, IReadOnlyList<MathScore> Leaders);
