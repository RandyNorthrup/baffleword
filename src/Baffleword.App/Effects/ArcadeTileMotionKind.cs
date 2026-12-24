// <copyright file="ArcadeTileMotionKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// How a tile moves when the Arcade board changes.
/// </summary>
public enum ArcadeTileMotionKind
{
    /// <summary>A burst tile swells, then shrinks away and fades.</summary>
    Pop,

    /// <summary>A burst wildcard fades its word's letter in (the reveal's frames 7 and 8), then pops.</summary>
    RevealPop,

    /// <summary>A tile falls into the gap below it, faster and faster.</summary>
    Fall,

    /// <summary>A new tile drops in from above the board and bounces as it lands.</summary>
    Drop,

    /// <summary>A shaken tile wobbles side to side as its letter changes.</summary>
    Shake,

    /// <summary>Reduced motion: a burst tile fades away where it is.</summary>
    FadeOut,

    /// <summary>Reduced motion: a new or shaken tile fades in where it rests.</summary>
    FadeIn,

    /// <summary>The tile slides to its square from where it was (a board turn, a swap): from its offsets to rest.</summary>
    Slide,

    /// <summary>A spinner's flip: its letter folds away and back as it turns to its next face.</summary>
    Flip,
}
