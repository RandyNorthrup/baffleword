// <copyright file="FxTrailColors.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The colors a look gives the word trail, in place of its preset's: the dark under-stroke, the soft glow, the body
/// of the ribbon and its bright core. The release tints (accepted, rejected) stay the preset's.
/// </summary>
/// <param name="Outline">The dark under-stroke that keeps the ribbon clear of light tiles.</param>
/// <param name="Glow">The soft outer glow.</param>
/// <param name="Body">The ribbon's body and its nodes.</param>
/// <param name="Core">The bright core line and the nodes' centers.</param>
/// <param name="Finish">The decorative material along the path.</param>
public readonly record struct FxTrailColors(SKColor Outline, SKColor Glow, SKColor Body, SKColor Core, TrailFinish Finish = TrailFinish.World);
