// <copyright file="HighScoreKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// The tables the High Scores screen can show for a board.
/// </summary>
public enum HighScoreKind
{
    /// <summary>The classic Tournament table: fresh boards.</summary>
    Tournament,

    /// <summary>The Seeded table: rounds played from board codes, each score with its code.</summary>
    Seeded,

    /// <summary>The Daily records: one attempt per day, each with its date.</summary>
    Daily,
}
