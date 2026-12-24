// <copyright file="TextContrastReading.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia.Media;

/// <summary>
/// One visible text's contrast as drawn (see <see cref="TextContrast"/>): the ratio that 98% of the pixels behind its
/// ink reach, or for an outlined heading its fill's worst stop against its outline.
/// </summary>
/// <param name="Text">The text, shortened for messages.</param>
/// <param name="Ratio">The contrast ratio.</param>
/// <param name="Foreground">The text color at its worst.</param>
/// <param name="Background">The background color at that ratio (a heading's outline).</param>
/// <param name="Heading">Whether the text is an outlined display heading.</param>
internal sealed record TextContrastReading(string Text, double Ratio, Color Foreground, Color Background, bool Heading)
{
    /// <summary>Gets a value indicating whether the text reaches WCAG AA (4.5:1).</summary>
    public bool Passes => Ratio >= Wcag.MinimumTextContrast;

    /// <inheritdoc/>
    public override string ToString() => Heading
        ? string.Create(CultureInfo.InvariantCulture, $"heading '{Text}' fill {Wcag.Hex(Foreground)} on its outline {Wcag.Hex(Background)} = {Ratio:F2}:1")
        : string.Create(CultureInfo.InvariantCulture, $"'{Text}' {Wcag.Hex(Foreground)} on {Wcag.Hex(Background)} = {Ratio:F2}:1");
}
