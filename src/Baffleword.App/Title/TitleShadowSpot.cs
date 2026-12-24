// <copyright file="TitleShadowSpot.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Avalonia;

/// <summary>
/// One contact shadow on the title table, in the stage's pixels: a soft ellipse near a sprite's base point.
/// </summary>
/// <param name="Base">The sprite's base point.</param>
/// <param name="Center">The shadow's center, offset from the base point away from the light.</param>
/// <param name="RadiusX">The ellipse's horizontal radius.</param>
/// <param name="RadiusY">The ellipse's vertical radius.</param>
public sealed record TitleShadowSpot(Point Base, Point Center, double RadiusX, double RadiusY);
