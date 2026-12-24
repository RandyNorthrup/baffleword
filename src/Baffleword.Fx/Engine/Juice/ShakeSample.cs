// <copyright file="ShakeSample.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// One screen-shake sample: the offset and tilt to apply to the effects layer.
/// </summary>
/// <param name="OffsetX">The horizontal offset in device-independent pixels.</param>
/// <param name="OffsetY">The vertical offset in device-independent pixels.</param>
/// <param name="RotationDegrees">The tilt in degrees.</param>
public readonly record struct ShakeSample(float OffsetX, float OffsetY, float RotationDegrees)
{
    /// <summary>Gets a value indicating whether the sample moves nothing.</summary>
    public bool IsZero => OffsetX is 0f && OffsetY is 0f && RotationDegrees is 0f;
}
