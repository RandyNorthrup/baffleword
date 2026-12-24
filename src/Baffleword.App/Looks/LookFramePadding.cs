// <copyright file="LookFramePadding.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia;

/// <summary>
/// How far a frame's rim and corner ornaments reach in, in image pixels, so a framed control keeps its content clear
/// of them. A corner ornament can be cleared beside the content or above and below it, so a frame has two paddings:
/// the standard one, which clears the corners across the frame, and the narrow one, for a frame drawn narrow (a rail
/// beside the board), which clears them downwards so the content keeps the frame's width. Zero for art whose content
/// may come up to its edges.
/// </summary>
/// <param name="Standard">The padding of a frame drawn at any shape: the corner ornaments cleared across.</param>
/// <param name="Narrow">The padding of a frame drawn narrow: the corner ornaments cleared downwards.</param>
public readonly record struct LookFramePadding(Thickness Standard, Thickness Narrow);
