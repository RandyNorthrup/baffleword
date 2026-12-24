// <copyright file="TileFaces.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

/// <summary>
/// The colors board tiles really show behind their letters. A tile face is the look's frame art, not a plain brush, so
/// the color is read from the rendered pixels with the letters and both effect layers hidden.
/// </summary>
internal static class TileFaces
{
    // The board's layers above the faces: the path trail, the letters and the bursts.
    private static readonly string[] _layersAboveTheFaces = ["UnderlayFx", "LetterGrid", "OverlayFx"];

    /// <summary>
    /// Gets the typical pixel of each face's middle (the middle 40% each way, where the letter sits), rendered with the
    /// letters and effects hidden; the window is restored afterwards.
    /// </summary>
    /// <param name="window">The shown window with the board.</param>
    /// <param name="faces">The tile faces.</param>
    /// <returns>One color per face, in order.</returns>
    public static List<Color> MiddleColors(Window window, IReadOnlyList<Control> faces)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(faces);
        List<IDisposable> hidden = [];
        RawFrame frame;
        try
        {
            foreach (Control layer in RenderHost.FindAll<Control>(window, c => _layersAboveTheFaces.Contains(c.Name)))
            {
                if (layer.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation) is { } undo)
                {
                    hidden.Add(undo);
                }
            }

            RenderHost.Pump();
            frame = RawFrame.Capture(window);
        }
        finally
        {
            foreach (IDisposable undo in hidden)
            {
                undo.Dispose();
            }

            RenderHost.Pump();
        }

        return [.. faces.Select(face => Middle(frame, face, window))];
    }

    private static Color Middle(RawFrame frame, Control face, Window window)
    {
        // Both corners, because the board enlarges its tiles: a face covers more of the window than its own size.
        Point origin = face.TranslatePoint(default, window) ?? throw new InvalidOperationException("The tile is not in the window.");
        Point end = face.TranslatePoint(new Point(face.Bounds.Width, face.Bounds.Height), window) ?? origin;
        var box = new Rect(origin, end);
        Rect middle = box.Deflate(new Thickness(box.Width * 0.3, box.Height * 0.3));
        List<Color> pixels = [];
        for (int y = (int)middle.Top; y < (int)Math.Ceiling(middle.Bottom); y++)
        {
            for (int x = (int)middle.Left; x < (int)Math.Ceiling(middle.Right); x++)
            {
                pixels.Add(frame.Pixel(x, y));
            }
        }

        return pixels.OrderBy(c => (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B)).ElementAt(pixels.Count / 2);
    }
}
