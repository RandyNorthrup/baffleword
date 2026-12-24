// <copyright file="TrophyMomentKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Results;

/// <summary>
/// The big moments a round's results celebrate on the trophy stage (see <see cref="TrophyMoment"/>).
/// </summary>
public enum TrophyMomentKind
{
    /// <summary>A ranked round's score is first in its high-score table.</summary>
    FirstPlace,

    /// <summary>A Daily completion grew the streak to 3, 7, 30 or 100 days, or a further multiple of 100.</summary>
    DailyStreak,

    /// <summary>An Arcade world's last level was cleared.</summary>
    WorldCleared,

    /// <summary>An Endless run beat the best Endless score.</summary>
    EndlessBest,

    /// <summary>An Arcade boss beaten: its world's last level, so the world cleared too, in one moment.</summary>
    BossDefeated,
}
