// <copyright file="LookTitleShadow.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia;

/// <summary>
/// The soft contact shadow under every title sprite in one theme variant. The sprites carry no shadow of their own, so
/// they can move; the engine draws one at each base point, falling away from the scene's light.
/// </summary>
/// <param name="Offset">How far the shadow's center falls from the base point, as shares of the sprite's footprint.</param>
/// <param name="Size">The shadow ellipse's width and height, as shares of the footprint.</param>
/// <param name="Opacity">The shadow's darkness at its center, from 0 to 1.</param>
public sealed record LookTitleShadow(Vector Offset, Size Size, double Opacity);
