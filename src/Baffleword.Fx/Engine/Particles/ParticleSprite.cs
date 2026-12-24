// <copyright file="ParticleSprite.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A sprite in the particle atlas. All sprites are white and tinted per particle by its color ramp.
/// </summary>
public enum ParticleSprite
{
    /// <summary>A soft radial glow.</summary>
    Glow,

    /// <summary>A small round dot with a bright core.</summary>
    Dot,

    /// <summary>An elongated spark with a hot head and a soft tail.</summary>
    Streak,

    /// <summary>A four-point star with a soft halo.</summary>
    Star,

    /// <summary>A thin, sharp four-point glint.</summary>
    Twinkle,

    /// <summary>A thin ring for shock rings and pops.</summary>
    Ring,

    /// <summary>A rounded paper rectangle for confetti.</summary>
    Confetti,
}
