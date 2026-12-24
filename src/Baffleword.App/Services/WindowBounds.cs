// <copyright file="WindowBounds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.Globalization;

/// <summary>
/// Where a window sits and how large it is: its top-left corner in screen pixels, its size in device-independent pixels
/// (as Avalonia positions and sizes a window).
/// </summary>
/// <param name="X">The left edge in screen pixels.</param>
/// <param name="Y">The top edge in screen pixels.</param>
/// <param name="Width">The width in device-independent pixels.</param>
/// <param name="Height">The height in device-independent pixels.</param>
public readonly record struct WindowBounds(int X, int Y, double Width, double Height)
{
    /// <summary>
    /// Formats the bounds for the settings table: "x,y,width,height", invariant.
    /// </summary>
    /// <returns>The stored form.</returns>
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{X},{Y},{Width:0.##},{Height:0.##}");

    /// <summary>
    /// Parses the stored form; anything else (a missing part, a non-number, a size not above zero) is refused.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="bounds">The bounds, or default when refused.</param>
    /// <returns><see langword="true"/> when the value is a usable set of bounds.</returns>
    public static bool TryParse(string? value, out WindowBounds bounds)
    {
        bounds = default;
        string[] parts = (value ?? string.Empty).Split(',');
        if (parts.Length != 4
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
            || !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double width)
            || !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double height)
            || !double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
        {
            return false;
        }

        bounds = new WindowBounds(x, y, width, height);
        return true;
    }
}
