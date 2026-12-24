// <copyright file="RibbonArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;

/// <summary>
/// A 3-slice ribbon banner: its picture and how far each end cap (the folded tail and the fold) reaches in, in the
/// picture's pixels. Only the middle stretches; the heading sits on the front band.
/// </summary>
/// <param name="Image">The ribbon's picture.</param>
/// <param name="LeftCap">The left end cap's width, in the picture's pixels.</param>
/// <param name="RightCap">The right end cap's width, in the picture's pixels.</param>
/// <param name="Text">The heading's color on the ribbon's band: light on crimson, dark brown on gold.</param>
public sealed record RibbonArt(IImage Image, double LeftCap, double RightCap, Color Text);
