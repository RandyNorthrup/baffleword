// <copyright file="LookRoom.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The screens that can each have a scene of their own (the themed rooms of the menu look, a world's or scape's
/// gameplay and results scenes). A look without a room's own scene shows its main scene there.
/// </summary>
public enum LookRoom
{
    /// <summary>The title screen (the main menu).</summary>
    Title,

    /// <summary>The Play hub.</summary>
    Play,

    /// <summary>The Custom setup screen: a game-master's table.</summary>
    Custom,

    /// <summary>Statistics: an explorer's study.</summary>
    Statistics,

    /// <summary>Settings: a workshop.</summary>
    Settings,

    /// <summary>Achievements: a trophy room.</summary>
    Achievements,

    /// <summary>High scores: a hall of fame.</summary>
    HighScores,

    /// <summary>How to Play: a reading nook.</summary>
    HowToPlay,

    /// <summary>About: a reading nook.</summary>
    About,

    /// <summary>A round in play.</summary>
    Game,

    /// <summary>A round's results.</summary>
    Results,

    /// <summary>The trophy stage: a round's results for a big moment (a world's and a scape's own set piece).</summary>
    Trophy,
}
