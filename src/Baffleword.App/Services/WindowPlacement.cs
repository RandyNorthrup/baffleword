// <copyright file="WindowPlacement.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia;

/// <summary>
/// Decides where the windowed game opens: where the player left it, kept on a screen that is still connected, or, the
/// first time, at <see cref="FirstRunShare"/> of the primary screen's work area, centered.
/// </summary>
public static class WindowPlacement
{
    /// <summary>
    /// The share of the work area, across and down, a window opens at when no bounds are stored.
    /// </summary>
    public const double FirstRunShare = 0.8;

    // How much of a stored window's top edge, in screen pixels, must still be on a screen for it to open there: enough of
    // the title bar to grab. Less than that and the window is moved onto the primary screen.
    private const int GrabWidth = 120;
    private const int GrabHeight = 24;

    /// <summary>
    /// Places the window.
    /// </summary>
    /// <param name="stored">The bounds stored when the player last had the window open, if any.</param>
    /// <param name="screens">The screens connected now; with none, the stored bounds (or the minimum size) are kept.</param>
    /// <param name="minimum">The window's minimum size in device-independent pixels.</param>
    /// <returns>
    /// The bounds to open at: the stored ones when enough of their top edge is on a connected screen, shrunk to that
    /// screen's work area and moved inside it; otherwise centered on the primary screen at the stored size, or at
    /// <see cref="FirstRunShare"/> of its work area when nothing was stored, never below the minimum or above the work
    /// area.
    /// </returns>
    public static WindowBounds Place(WindowBounds? stored, IReadOnlyList<ScreenArea> screens, Size minimum)
    {
        ArgumentNullException.ThrowIfNull(screens);
        if (screens.Count == 0)
        {
            return stored ?? new WindowBounds(0, 0, minimum.Width, minimum.Height);
        }

        if (stored is { } bounds && ScreenHolding(bounds, screens) is { } home)
        {
            return Fit(bounds.Width, bounds.Height, home, minimum, new PixelPoint(bounds.X, bounds.Y));
        }

        ScreenArea primary = screens.FirstOrDefault(screen => screen.IsPrimary);
        if (primary.Scaling <= 0)
        {
            primary = screens[0];
        }

        double width = stored?.Width ?? primary.WorkingArea.Width / Scale(primary) * FirstRunShare;
        double height = stored?.Height ?? primary.WorkingArea.Height / Scale(primary) * FirstRunShare;
        return Fit(width, height, primary, minimum, corner: null);
    }

    private static double Scale(ScreenArea screen) => screen.Scaling > 0 ? screen.Scaling : 1;

    // The screen that holds the most of the window's grab strip (the top of its title bar), if any holds enough of it.
    private static ScreenArea? ScreenHolding(WindowBounds bounds, IReadOnlyList<ScreenArea> screens)
    {
        ScreenArea? best = null;
        long bestArea = 0;
        foreach (ScreenArea screen in screens)
        {
            int widthOnScreen = (int)Math.Round(bounds.Width * Scale(screen));
            var strip = new PixelRect(bounds.X, bounds.Y, Math.Max(1, widthOnScreen), GrabHeight);
            PixelRect shared = strip.Intersect(screen.WorkingArea);
            long area = (long)shared.Width * shared.Height;
            if (shared.Width >= Math.Min(GrabWidth, strip.Width) && shared.Height >= GrabHeight && area > bestArea)
            {
                best = screen;
                bestArea = area;
            }
        }

        return best;
    }

    // The size clamped between the minimum and the work area, at the corner given (moved inside the work area) or centered.
    private static WindowBounds Fit(double width, double height, ScreenArea screen, Size minimum, PixelPoint? corner)
    {
        double scale = Scale(screen);
        PixelRect area = screen.WorkingArea;
        double maxWidth = area.Width / scale;
        double maxHeight = area.Height / scale;
        double fittedWidth = Math.Min(Math.Max(width, minimum.Width), Math.Max(minimum.Width, maxWidth));
        double fittedHeight = Math.Min(Math.Max(height, minimum.Height), Math.Max(minimum.Height, maxHeight));
        int pixelWidth = (int)Math.Round(fittedWidth * scale);
        int pixelHeight = (int)Math.Round(fittedHeight * scale);

        int x;
        int y;
        if (corner is { } at)
        {
            x = Math.Clamp(at.X, area.X, Math.Max(area.X, area.Right - pixelWidth));
            y = Math.Clamp(at.Y, area.Y, Math.Max(area.Y, area.Bottom - pixelHeight));
        }
        else
        {
            x = area.X + Math.Max(0, (area.Width - pixelWidth) / 2);
            y = area.Y + Math.Max(0, (area.Height - pixelHeight) / 2);
        }

        return new WindowBounds(x, y, Math.Round(fittedWidth, 2), Math.Round(fittedHeight, 2));
    }
}
