// <copyright file="SpriteClipMode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// How a sprite clip plays (<see cref="SpriteClip"/>).
/// </summary>
public enum SpriteClipMode
{
    /// <summary>Every frame once, then the last frame held.</summary>
    Once,

    /// <summary>Every frame, over and over.</summary>
    Loop,

    /// <summary>A named segment once, then its last frame held.</summary>
    Segment,

    /// <summary>A range of frames once, then its last frame held.</summary>
    Range,

    /// <summary>The frames before a named segment once, then the segment over and over.</summary>
    IntroThenLoop,

    /// <summary>Every frame once, then the idle frame held for the idle time, over and over.</summary>
    IdleCycle,
}
