// <copyright file="FxSpawnShape.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Where in its target an emitter places new particles.
/// </summary>
public enum FxSpawnShape
{
    /// <summary>At the target's center.</summary>
    Point,

    /// <summary>Anywhere inside the target rectangle (inset by the emitter's inset).</summary>
    Area,

    /// <summary>On the target rectangle's outline.</summary>
    Outline,
}
