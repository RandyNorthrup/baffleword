// <copyright file="TitlePiece.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Avalonia;
using Baffleword.App.Looks;

/// <summary>
/// A sprite the title shows: a spot's prop or stand-in, or a creature.
/// </summary>
/// <param name="Item">The sprite.</param>
/// <param name="Pin">The edges it follows when the screen crops them.</param>
/// <param name="PinBox">The box its pin is measured on: a spot's prop box, so its prop and stand-in move together.</param>
/// <param name="Spot">The spot it holds, or <see langword="null"/> for a creature.</param>
/// <param name="IsProp">Whether it is the spot's world prop (which plays a hint when clicked).</param>
/// <param name="Letter">The live letter on a tile it holds, or <see langword="null"/>.</param>
public sealed record TitlePiece(LookTitleItem Item, TitleEdges Pin, Rect PinBox, LookTitleSpot? Spot, bool IsProp, LookTitleLetter? Letter);
