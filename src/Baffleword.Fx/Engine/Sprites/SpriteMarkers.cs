// <copyright file="SpriteMarkers.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The marker frames of a sprite sheet a clip can cross: the moment of a hit (<c>impact_frame</c>) and the moment the
/// sheet hands its subject to the engine (<c>release_frame</c>, a coin flying off).
/// </summary>
[Flags]
public enum SpriteMarkers
{
    /// <summary>No marker.</summary>
    None = 0,

    /// <summary>The impact frame, as it starts.</summary>
    Impact = 1,

    /// <summary>The release frame, as it ends: the last frame that draws what is let go has shown.</summary>
    Release = 2,
}
