// <copyright file="FocusRings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Baffleword.App.Controls;

/// <summary>
/// Checks the keyboard focus ring a <see cref="NineSliceFrame"/> draws: the frame says it shows focus, it uses the
/// theme's two ring colors, and the window's pixels just outside its edge really show the ring's light band.
/// </summary>
internal static class FocusRings
{
    // How far a ring pixel may be from the ring color, summed over the three channels (anti-aliasing and the glow).
    private const int Tolerance = 60;

    /// <summary>
    /// Describes what is wrong with a frame's focus ring, or returns <see langword="null"/> when it is drawn.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <param name="frame">The frame that should show focus.</param>
    /// <param name="theme">The theme the window shows.</param>
    /// <returns>The problem, or <see langword="null"/>.</returns>
    public static string? Problem(Window window, NineSliceFrame frame, ThemeVariant theme)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(frame);
        if (!frame.ShowsFocus)
        {
            return $"{Describe(frame)} does not show the focus ring";
        }

        Color outer = RenderHost.Resource<ISolidColorBrush>("FocusRingBrush", theme).Color;
        Color inner = RenderHost.Resource<ISolidColorBrush>("FocusRingInnerBrush", theme).Color;
        if (frame.FocusRingBrush is not ISolidColorBrush ring || ring.Color != outer
            || frame.FocusRingInnerBrush is not ISolidColorBrush ringInner || ringInner.Color != inner)
        {
            return $"{Describe(frame)} does not draw the theme's two ring colors";
        }

        // The light band is centered FocusRingOffset outside the frame's left and right edges.
        RawFrame pixels = RawFrame.Capture(window);
        foreach (double x in new[] { -NineSliceFrame.FocusRingOffset, frame.Bounds.Width + NineSliceFrame.FocusRingOffset })
        {
            Point point = frame.TranslatePoint(new Point(x, frame.Bounds.Height / 2), window) ?? default;
            Color shown = pixels.Pixel((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
            int distance = Math.Abs(shown.R - outer.R) + Math.Abs(shown.G - outer.G) + Math.Abs(shown.B - outer.B);
            if (distance > Tolerance)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{Describe(frame)}: the pixel at {point} is {Wcag.Hex(shown)}, not the ring's {Wcag.Hex(outer)}");
            }
        }

        return null;
    }

    private static string Describe(NineSliceFrame frame) => string.IsNullOrEmpty(frame.Name) ? "the frame" : frame.Name;
}
