// <copyright file="QuadGeometry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A rotated quad: center, half extents and the cosine and sine of its rotation.
/// </summary>
/// <param name="CenterX">The horizontal center.</param>
/// <param name="CenterY">The vertical center.</param>
/// <param name="HalfWidth">Half the width along the rotated x axis.</param>
/// <param name="HalfHeight">Half the height along the rotated y axis.</param>
/// <param name="Cos">The cosine of the rotation.</param>
/// <param name="Sin">The sine of the rotation.</param>
internal readonly record struct QuadGeometry(float CenterX, float CenterY, float HalfWidth, float HalfHeight, float Cos, float Sin);
