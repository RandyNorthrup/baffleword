// <copyright file="FxPoint.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A point in effects-layer coordinates: device-independent pixels with the origin at the layer's top-left corner.
/// </summary>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
public readonly record struct FxPoint(float X, float Y);
