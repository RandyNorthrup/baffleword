// <copyright file="ParticleShape.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// How a particle's quad is oriented and deformed.
/// </summary>
public enum ParticleShape
{
    /// <summary>A rotating sprite quad.</summary>
    Billboard,

    /// <summary>A quad aligned with and stretched along the velocity (sparks, motion streaks).</summary>
    Streak,

    /// <summary>A quad whose width follows cos(flip) to fake a 3D tumble, with a darker back face.</summary>
    Confetti,
}
