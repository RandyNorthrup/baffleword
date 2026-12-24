// <copyright file="SpriteRegion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Where a sprite sits in the particle atlas.
/// </summary>
/// <param name="Source">The texel rectangle, inset half a texel against bilinear bleeding.</param>
/// <param name="Aspect">The sprite's width divided by its height.</param>
internal readonly record struct SpriteRegion(SKRect Source, float Aspect);
