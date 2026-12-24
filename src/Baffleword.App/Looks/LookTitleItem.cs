// <copyright file="LookTitleItem.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia;

/// <summary>
/// One sprite of the title: its art per variant and where it stands in the title's layout (in the layout's own pixels,
/// the title scene's size).
/// </summary>
/// <param name="Image">The sprite in each variant.</param>
/// <param name="Box">The box the sprite fills; a box past the layout's edge is cropped on purpose.</param>
/// <param name="Base">The point where it stands on the table, where its contact shadow goes.</param>
/// <param name="Footprint">The width of the part that touches the table, which sizes the shadow.</param>
/// <param name="Z">The draw order: lower first.</param>
public sealed record LookTitleItem(LookImageSet Image, Rect Box, Point Base, double Footprint, int Z);
