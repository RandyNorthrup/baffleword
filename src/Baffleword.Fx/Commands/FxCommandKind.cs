// <copyright file="FxCommandKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Identifies the type of an <see cref="FxCommand"/> without a type test.
/// </summary>
public enum FxCommandKind
{
    /// <summary>A tile joined the selection.</summary>
    TileSelected,

    /// <summary>The selection path changed or was cleared.</summary>
    PathUpdated,

    /// <summary>A submitted word was accepted.</summary>
    WordAccepted,

    /// <summary>A submitted word was rejected.</summary>
    WordRejected,

    /// <summary>A floating score label pops.</summary>
    ScorePopped,

    /// <summary>An achievement sparkle bursts.</summary>
    AchievementSparkle,

    /// <summary>The quality preference changed.</summary>
    SetQuality,

    /// <summary>The reduced-motion preference changed.</summary>
    SetReducedMotion,

    /// <summary>The host asks for a warm-up pass (for example at mode start).</summary>
    Warmup,

    /// <summary>All running effects stop immediately.</summary>
    ClearEffects,

    /// <summary>A hint points at a tile: a glow pulse with the select pop.</summary>
    HintPulse,

    /// <summary>A hint reveals a word's path as a ghost trail that fades on its own.</summary>
    HintTrail,

    /// <summary>A found word revealed Cipher letters: each revealed tile pops a ring and sparkles.</summary>
    TilesRevealed,

    /// <summary>A scene's ambient particles start, change area or stop.</summary>
    SetAmbient,

    /// <summary>A named preset plays once on a rectangle (for example a title prop's hint).</summary>
    PresetPlayed,

    /// <summary>A sprite sheet plays once over a tile.</summary>
    SpritePlayed,

    /// <summary>Coins are collected from a tile and fly to a point.</summary>
    CoinsFlown,

    /// <summary>The colors the word trail is drawn in changed (the look changed).</summary>
    SetTrailColors,
}
