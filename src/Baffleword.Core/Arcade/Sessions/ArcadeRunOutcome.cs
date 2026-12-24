// <copyright file="ArcadeRunOutcome.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How an arcade run ended. The names are stored with saved runs, so a member must never be renamed.
/// </summary>
public enum ArcadeRunOutcome
{
    /// <summary>A Level Run missed a level's target.</summary>
    Failed,

    /// <summary>A Level Run cleared every level of its world.</summary>
    WorldCleared,

    /// <summary>The player left the run before it ended.</summary>
    Quit,

    /// <summary>An Endless run's time ran out.</summary>
    TimeUp,
}
