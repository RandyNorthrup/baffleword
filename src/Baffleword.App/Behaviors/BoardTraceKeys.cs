// <copyright file="BoardTraceKeys.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Behaviors;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

/// <summary>Spatial keyboard traversal of the rendered tiles, including rotated boards and cascades.</summary>
internal static class BoardTraceKeys
{
    /// <summary>Moves focus, selects a tile, submits a trace or clears it.</summary>
    /// <typeparam name="T">The tile model carried by each focusable cell.</typeparam>
    /// <param name="board">The board.</param>
    /// <param name="e">The focused tile's key event.</param>
    /// <param name="select">Adds the tile through the normal tracing path.</param>
    /// <param name="submit">Releases the trace.</param>
    /// <param name="cancel">Abandons the trace.</param>
    public static void Handle<T>(ItemsControl board, KeyEventArgs e, Action<T> select, Action submit, Action cancel)
        where T : class
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Source is not Control { Tag: T tile } current)
        {
            return;
        }

        Point Centre(Control control) => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), board) ?? default;
        IEnumerable<Control> Cells() => board.GetVisualDescendants().OfType<Control>().Where(c => c.Tag is T && c.Focusable && c.IsEffectivelyVisible);
        Point origin = Centre(current);
        switch (e.Key)
        {
            case Key.Space:
                select(tile);
                break;
            case Key.Enter:
                submit();

                // A played word's tiles burst and new ones fall in: once they are laid out, the cursor goes to the tile now
                // nearest its square, so the keyboard never loses the board.
                Dispatcher.UIThread.Post(
                    () =>
                    {
                        IInputElement? focused = TopLevel.GetTopLevel(board)?.FocusManager?.GetFocusedElement();
                        if (board.IsEffectivelyVisible && focused is null or Control { Tag: T, Focusable: false })
                        {
                            Cells().MinBy(cell => ((Vector)(Centre(cell) - origin)).Length)?.Focus(NavigationMethod.Directional);
                        }
                    },
                    DispatcherPriority.Background);
                break;
            case Key.Back:
                cancel();
                break;
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
                bool horizontal = e.Key is Key.Left or Key.Right;
                int sign = e.Key is Key.Left or Key.Up ? -1 : 1;
                Control? next = Cells().Where(cell => cell != current)
                    .Select(cell => (Cell: cell, Delta: (Vector)(Centre(cell) - origin)))
                    .Where(item => horizontal
                        ? item.Delta.X * sign > 1 && Math.Abs(item.Delta.Y) < current.Bounds.Height / 3
                        : item.Delta.Y * sign > 1 && Math.Abs(item.Delta.X) < current.Bounds.Width / 3)
                    .OrderBy(item => item.Delta.Length).Select(item => item.Cell).FirstOrDefault();
                next?.Focus(NavigationMethod.Directional);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
