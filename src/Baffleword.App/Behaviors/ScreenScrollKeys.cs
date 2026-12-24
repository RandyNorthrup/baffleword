// <copyright file="ScreenScrollKeys.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Behaviors;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

/// <summary>
/// Scrolls a screen's text from the keyboard, or a controller mapped to it. A page to read, such as the guide or the
/// license notices, has nothing in it to focus, so its scroller never sees a key: the window gives it the ones nothing
/// else took. The arrows move the focus first, and scroll once there is nowhere further to go that way.
/// </summary>
public static class ScreenScrollKeys
{
    private const double ArrowStep = 60;
    private const double PageShare = 0.9;

    /// <summary>
    /// Scrolls the scroller the player sees: the one around the focus, else the largest on the screen.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="key">The key pressed.</param>
    /// <returns><see langword="true"/> when something scrolled.</returns>
    public static bool TryScroll(TopLevel window, Key key)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (key is not (Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End) || Find(window) is not { } scroller)
        {
            return false;
        }

        double furthest = Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height);
        double page = scroller.Viewport.Height * PageShare;
        double to = key switch
        {
            Key.Up => scroller.Offset.Y - ArrowStep,
            Key.Down => scroller.Offset.Y + ArrowStep,
            Key.PageUp => scroller.Offset.Y - page,
            Key.PageDown => scroller.Offset.Y + page,
            Key.Home => 0,
            _ => furthest,
        };
        double before = scroller.Offset.Y;
        scroller.Offset = scroller.Offset.WithY(Math.Clamp(to, 0, furthest));
        return Math.Abs(scroller.Offset.Y - before) > double.Epsilon;
    }

    private static ScrollViewer? Find(TopLevel window)
    {
        ScrollViewer? around = (window.FocusManager?.GetFocusedElement() as Visual)?.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault(Scrolls);
        return around ?? window.GetVisualDescendants()
            .OfType<ScrollViewer>()
            .Where(scroller => Scrolls(scroller) && IsInFront(window, scroller))
            .MaxBy(scroller => scroller.Bounds.Width * scroller.Bounds.Height);
    }

    private static bool Scrolls(ScrollViewer scroller) =>
        scroller.IsEffectivelyVisible && scroller.IsEffectivelyEnabled && scroller.Extent.Height > scroller.Viewport.Height + 1;

    // A dialog over the screen keeps its keys from what is behind it.
    private static bool IsInFront(TopLevel window, ScrollViewer scroller)
    {
        Point? middle = scroller.TranslatePoint(new Point(scroller.Bounds.Width / 2, scroller.Bounds.Height / 2), window);
        return middle is { } point
            && (window.InputHitTest(point) is not Visual hit || hit == scroller || scroller.IsVisualAncestorOf(hit) || hit.IsVisualAncestorOf(scroller));
    }
}
