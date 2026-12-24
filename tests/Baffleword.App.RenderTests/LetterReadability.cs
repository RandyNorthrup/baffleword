// <copyright file="LetterReadability.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Media;

/// <summary>
/// How readable one tile letter is over the path trail (see <see cref="Readability"/>).
/// </summary>
/// <param name="GlyphPixels">The letter's pixels in the render without the trail.</param>
/// <param name="KeptFraction">The fraction of those pixels that still show the letter color with the trail.</param>
/// <param name="TrailPixelsAroundLetter">Pixels around the letter (outside its halo) that the trail changed.</param>
/// <param name="RingContrast">The contrast of the letter fill against the mean color just outside the letter, with the trail.</param>
/// <param name="Ring">That mean color.</param>
internal sealed record LetterReadability(int GlyphPixels, double KeptFraction, int TrailPixelsAroundLetter, double RingContrast, Color Ring);
