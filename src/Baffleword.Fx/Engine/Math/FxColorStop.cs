// <copyright file="FxColorStop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One stop of a <see cref="ColorRamp"/>.
/// </summary>
/// <param name="Position">The normalized particle life in [0, 1] at which the color applies.</param>
/// <param name="Color">The unpremultiplied color including alpha.</param>
public readonly record struct FxColorStop(float Position, SKColor Color);
