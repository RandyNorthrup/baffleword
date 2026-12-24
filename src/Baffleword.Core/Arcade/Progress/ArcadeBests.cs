// <copyright file="ArcadeBests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The player's arcade bests over every saved run.
/// </summary>
/// <param name="EndlessRuns">How many Endless runs were played.</param>
/// <param name="EndlessBestScore">The best Endless score; 0 before the first run.</param>
/// <param name="EndlessLongestSurvival">The longest Endless survival time.</param>
/// <param name="LevelRuns">How many Level Runs were played.</param>
/// <param name="LevelRunBestScore">The best Level Run score.</param>
public sealed record ArcadeBests(int EndlessRuns, int EndlessBestScore, TimeSpan EndlessLongestSurvival, int LevelRuns, int LevelRunBestScore)
{
    /// <summary>Gets the bests before any run.</summary>
    public static ArcadeBests None { get; } = new(0, 0, TimeSpan.Zero, 0, 0);
}
