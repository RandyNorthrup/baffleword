// <copyright file="FxParticleMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// How a scene's sheet particles move. Each motion is a tuned emitter (see <see cref="SheetAmbient"/>), so a look only
/// says which of its sheet's frames move how; look.json spells them in lower case (<c>fall</c>).
/// </summary>
public enum FxParticleMotion
{
    /// <summary>Drifts down, swaying and turning: petals, leaves, snow, confetti, paper.</summary>
    Fall,

    /// <summary>Drifts up and fades: embers, sparks, steam, bubbles.</summary>
    Rise,

    /// <summary>Drifts slowly every way: motes, bokeh, dust.</summary>
    Drift,

    /// <summary>Wanders up and across, flapping its two frames: butterflies and birds.</summary>
    Flutter,

    /// <summary>Glints in place, swelling and fading: stars, sparkles and glints.</summary>
    Twinkle,

    /// <summary>Falls fast on a slant: rain and spray.</summary>
    Rain,

    /// <summary>Crosses the sky now and then, fast and low: shooting stars and meteors.</summary>
    Shoot,
}
