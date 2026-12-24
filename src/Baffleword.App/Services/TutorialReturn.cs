// <copyright file="TutorialReturn.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Where the tracing tutorial goes when it ends.
/// </summary>
public enum TutorialReturn
{
    /// <summary>On to the round the player chose on the Play hub (the first Play).</summary>
    PlayRound,

    /// <summary>Back to How to Play, which replayed it.</summary>
    HowToPlay,

    /// <summary>Back to Settings, which replayed it.</summary>
    Settings,
}
