// <copyright file="LookParticleEmitter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// One emitter of a look's particles: which of the sheet's frames it draws, how they move, how many and how large.
/// </summary>
/// <param name="Frames">The frames drawn, each a single frame or a two-frame flap or tumble.</param>
/// <param name="Motion">How they move.</param>
/// <param name="Rate">Particles per second per megapixel of the region, before the quality tier thins them.</param>
/// <param name="Size">The size range, as shares of the region's shorter edge.</param>
/// <param name="Region">The region they start in, as fractions of the scene.</param>
/// <param name="Angle">Their direction of travel in degrees (0 is right, 90 is down), or <see langword="null"/> for the motion's own.</param>
public sealed record LookParticleEmitter(
    IReadOnlyList<LookParticleFrame> Frames,
    FxParticleMotion Motion,
    float Rate,
    FxRange Size,
    FxRect Region,
    float? Angle);
