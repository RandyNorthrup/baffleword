// <copyright file="CipherGlyphShape.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

/// <summary>
/// One cipher symbol's drawing on the <see cref="CipherGlyphShapes.DesignSize"/> grid: a shape to fill, lines to
/// stroke, or both. Path data uses the SVG mini-language.
/// </summary>
/// <param name="Name">The symbol's spoken name (<see cref="Core.Variants.CipherSymbols.Names"/>).</param>
/// <param name="Fill">The path filled with the foreground, or <see langword="null"/>.</param>
/// <param name="Stroke">The path stroked with round caps and joins, or <see langword="null"/>.</param>
public sealed record CipherGlyphShape(string Name, string? Fill, string? Stroke);
