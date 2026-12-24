// <copyright file="LookTitleLetter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia;

/// <summary>
/// A live letter drawn on a blank tile a title creature holds (the art leaves the tile blank so the letter is real text).
/// </summary>
/// <param name="Text">The letter: one or two characters.</param>
/// <param name="Center">The tile face's center, in the title layout's pixels.</param>
/// <param name="Size">The tile face's size, in the title layout's pixels.</param>
/// <param name="Angle">The face's tilt in degrees, clockwise.</param>
public sealed record LookTitleLetter(string Text, Point Center, Size Size, double Angle);
