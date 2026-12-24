// <copyright file="TextContrast.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.VisualTree;
using Baffleword.App.Controls;
using Baffleword.App.Views;

/// <summary>
/// The readability gates, measured on a rendered window's pixels: every visible text against what is really drawn
/// behind it (a scene, frame art, felt or a card), and every visible text's size on screen.
/// </summary>
/// <remarks>
/// <para>
/// Contrast is measured by rendering the window twice, once as it is and once with every text hidden. The pixels that
/// change are a text's ink; the second render gives the background under that ink and in a two-pixel ring around it,
/// the pixels a reader tells the letters apart from. Each of those background pixels is compared with the text's color
/// (composited over it when translucent, at the worst stop of a gradient), and the text passes when 98% of them reach
/// 4.5:1 (WCAG AA), so a stray dust mote or an anti-aliased frame edge cannot decide the result but a real low-contrast
/// patch does. Text with no ink at all (drawn in its background's own color) is measured over its whole box.
/// </para>
/// <para>
/// Display headings are outlined: their fill must reach 4.5:1 against their own outline, which separates them from
/// whatever lies behind. Text inside a deliberately faded subtree (opacity below 1: a paused board, a disabled button)
/// is skipped, as WCAG exempts inactive controls.
/// </para>
/// <para>
/// Only each text's own box is read, into buffers kept from one text to the next, so a full HD screen is measured
/// without allocating per pixel.
/// </para>
/// </remarks>
internal static class TextContrast
{
    /// <summary>The smallest text size on screen, in pixels, at every supported window size.</summary>
    public const double MinimumTextSize = 14;

    // The share of a text's background pixels allowed below the threshold.
    private const double Tolerance = 0.02;

    // A pixel whose three channels change by more than this in sum when the text is hidden is the text's ink.
    private const int InkThreshold = 36;

    // The ring around the ink whose background counts.
    private const int RingRadius = 2;

    // Long texts are cut to this many characters in messages.
    private const int MessageTextLength = 60;

    // The buffers the pixel work reuses, one set per thread (the render tests measure on the UI thread).
    [ThreadStatic]
    private static Scratch? _scratch;

    /// <summary>
    /// Finds visible text that does not reach 4.5:1 against the pixels drawn behind it. The window is rendered again
    /// with its text hidden and then restored.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <returns>A description of each failure.</returns>
    public static List<string> LowContrast(Window window) => [.. Measure(window).Where(reading => !reading.Passes).Select(reading => reading.ToString())];

    /// <summary>
    /// Measures every visible text's contrast against the pixels drawn behind it (text in a faded subtree is left out).
    /// The window is rendered again with its text hidden and then restored.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <returns>One reading per measured text.</returns>
    public static List<TextContrastReading> Measure(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return Measure(window, RawFrame.Capture(window), redraw: true);
    }

    /// <summary>
    /// Measures every visible text's contrast against the pixels drawn behind it (text in a faded subtree is left out),
    /// on a frame of the window as shown that the caller has just rendered and copied (see <see cref="RawFrame.Last"/>).
    /// The window is rendered once more, with its text hidden, and the text is then shown again.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <param name="shown">The window's latest frame.</param>
    /// <param name="redraw">
    /// Whether to render the window again once its text shows again; a caller that closes the window next can skip it.
    /// </param>
    /// <param name="judged">
    /// Which texts to judge, when not all: every text is still hidden for the background, so a text left out never
    /// stands in for another's background.
    /// </param>
    /// <returns>One reading per measured text.</returns>
    public static List<TextContrastReading> Measure(Window window, RawFrame shown, bool redraw, Func<Control, bool>? judged = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(shown);
        List<VisibleText> texts = Find(window);

        // The error banner, like a toast, is read on its own text and the screen's wherever it leaves it uncovered: text
        // it covers, even in part, isn't read while it shows.
        (ErrorBannerView View, Rect Area)? banner = ShownBanner(window);
        RawFrame bare = WithoutText(window, texts, redraw);
        Scratch scratch = _scratch ??= new Scratch();
        List<TextContrastReading> readings = [];
        foreach (VisibleText text in texts)
        {
            // A text that left the window while the background rendered (a toast whose time ran out) has lost its
            // look's colors: read now, it would be judged in the default black, so the gate fails on it instead.
            if (!text.Control.IsAttachedToVisualTree())
            {
                throw new InvalidOperationException($"'{Shorten(text.Text)}' left the window while it was measured");
            }

            if (text.Control.GetSelfAndVisualAncestors().Any(v => v.Opacity < 1) || (judged is not null && !judged(text.Control))
                || (banner is { } over && !text.Control.GetVisualAncestors().Contains(over.View) && over.Area.Intersects(Box(text.Control, window))))
            {
                continue;
            }

            TextContrastReading? reading = text.Control is HeadingText { Fill: { } fill, Outline: { } outline } heading && heading.OutlineWidth >= 1
                ? OutlinedReading(text, fill, outline, shown, bare, scratch)
                : InkReading(text, shown, bare, scratch);
            if (reading is not null)
            {
                readings.Add(reading);
            }
        }

        return readings;
    }

    /// <summary>
    /// Finds visible text drawn smaller than <paramref name="minimum"/> pixels on screen, render transforms included.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <param name="minimum">The smallest size allowed.</param>
    /// <returns>A description of each failure.</returns>
    public static List<string> SmallText(Window window, double minimum = MinimumTextSize)
    {
        ArgumentNullException.ThrowIfNull(window);
        List<string> problems = [];
        foreach (VisibleText text in Find(window))
        {
            double size = SizeOnScreen(text.Control, window);
            if (size < minimum - 0.05)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"'{Shorten(text.Text)}' is drawn at {size:F1} px, below {minimum:F0} px"));
            }
        }

        return problems;
    }

    /// <summary>
    /// Gets a text control's font size on screen: its font size times the scale of every transform above it.
    /// </summary>
    /// <param name="control">A <see cref="TextBlock"/> or <see cref="TextPresenter"/>.</param>
    /// <param name="window">The window.</param>
    /// <returns>The size in pixels.</returns>
    public static double SizeOnScreen(Control control, Window window)
    {
        ArgumentNullException.ThrowIfNull(control);
        double fontSize = control switch
        {
            TextBlock block => block.FontSize,
            TextPresenter presenter => presenter.FontSize,
            _ => throw new ArgumentException($"{control.GetType().Name} is not a text control.", nameof(control)),
        };

        Matrix transform = control.TransformToVisual(window) ?? Matrix.Identity;
        return fontSize * Math.Sqrt(Math.Abs((transform.M11 * transform.M22) - (transform.M12 * transform.M21)));
    }

    private static List<VisibleText> Find(Window window)
    {
        List<VisibleText> found = [];
        var client = new Rect(window.ClientSize);
        foreach (Visual visual in window.GetVisualDescendants())
        {
            string? text = visual switch
            {
                TextBlock block => block.Text ?? block.Inlines?.Text,
                TextPresenter presenter => presenter.Text,
                _ => null,
            };

            if (visual is not Control control || string.IsNullOrWhiteSpace(text) || !control.IsEffectivelyVisible || control.Bounds.Width <= 0 || control.Bounds.Height <= 0)
            {
                continue;
            }

            Rect box = Box(control, window);
            Rect area = InsideClips(VisibleArea(control, window).Intersect(client), box);
            if (area.Width >= 1 && area.Height >= 1)
            {
                found.Add(new VisibleText(control, text, area, area.Width * area.Height < (box.Width * box.Height) - 1));
            }
        }

        return found;
    }

    // The window rendered with every measured text hidden: the background behind each text's ink. The text shows again
    // afterwards.
    private static RawFrame WithoutText(Window window, List<VisibleText> texts, bool redraw)
    {
        List<IDisposable> hidden = [];
        try
        {
            foreach (VisibleText text in texts)
            {
                if (text.Control.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation) is { } undo)
                {
                    hidden.Add(undo);
                }
            }

            return RawFrame.Capture(window);
        }
        finally
        {
            foreach (IDisposable undo in hidden)
            {
                undo.Dispose();
            }

            if (redraw)
            {
                RenderHost.Pump(1);
            }
        }
    }

    private static TextContrastReading? InkReading(VisibleText text, RawFrame shown, RawFrame bare, Scratch scratch)
    {
        IBrush? brush = text.Control switch
        {
            TextBlock block => block.Foreground,
            TextPresenter presenter => presenter.Foreground,
            _ => null,
        };

        if (brush is null)
        {
            return null;
        }

        IReadOnlyList<Color> foregrounds = RenderHost.Colors(brush);
        int count = CollectSamples(text, shown, bare, scratch);
        if (count == 0)
        {
            return null;
        }

        // Each pixel keeps the text's worst stop over it; the reading is the ratio 98% of the pixels reach.
        Sample[] samples = scratch.Samples;
        for (int i = 0; i < count; i++)
        {
            Sample sample = samples[i];
            samples[i] = sample with { Key = WorstRatio(foregrounds, bare.Pixel(sample.X, sample.Y), out _) };
        }

        Array.Sort(samples, 0, count, SampleOrder.Instance);
        Sample reading = samples[(int)Math.Floor(count * Tolerance)];
        Color background = bare.Pixel(reading.X, reading.Y);
        double ratio = WorstRatio(foregrounds, background, out Color foreground);
        return new TextContrastReading(Shorten(text.Text), ratio, foreground, background, Heading: false);
    }

    // The lowest contrast of a text's colors (each stop of its brush, composited) over one background pixel.
    private static double WorstRatio(IReadOnlyList<Color> foregrounds, Color background, out Color worst)
    {
        double lowest = double.PositiveInfinity;
        worst = default;
        for (int i = 0; i < foregrounds.Count; i++)
        {
            Color foreground = foregrounds[i];
            double ratio = Wcag.ContrastRatio(Wcag.Over(foreground, background), background);
            if (ratio < lowest)
            {
                lowest = ratio;
                worst = foreground;
            }
        }

        return lowest;
    }

    private static TextContrastReading OutlinedReading(VisibleText text, IBrush fill, IBrush outline, RawFrame shown, RawFrame bare, Scratch scratch)
    {
        // A translucent outline shows the background through it: composite it over the typical pixel behind the heading,
        // the median by luminance.
        Color typical = Colors.White;
        int count = CollectSamples(text, shown, bare, scratch);
        if (count > 0)
        {
            Sample[] samples = scratch.Samples;
            for (int i = 0; i < count; i++)
            {
                Sample sample = samples[i];
                samples[i] = sample with { Key = Luminance(bare.Pixel(sample.X, sample.Y)) };
            }

            Array.Sort(samples, 0, count, SampleOrder.Instance);
            Sample median = samples[count / 2];
            typical = bare.Pixel(median.X, median.Y);
        }

        TextContrastReading? worst = null;
        foreach (Color edge in RenderHost.Colors(outline))
        {
            Color outlineShown = Wcag.Over(edge, typical);
            foreach (Color stop in RenderHost.Colors(fill))
            {
                double ratio = Wcag.ContrastRatio(Wcag.Over(stop, outlineShown), outlineShown);
                if (worst is null || ratio < worst.Ratio)
                {
                    worst = new TextContrastReading(Shorten(text.Text), ratio, stop, outlineShown, Heading: true);
                }
            }
        }

        return worst!;
    }

    // Collects the pixels whose background counts into the scratch samples, in reading order: the ink and a ring around
    // it, or the whole visible box when there is no ink. Only the text's box is read. Returns how many there are.
    private static int CollectSamples(VisibleText text, RawFrame shown, RawFrame bare, Scratch scratch)
    {
        int left = Math.Max(0, (int)Math.Floor(text.Area.Left));
        int top = Math.Max(0, (int)Math.Floor(text.Area.Top));
        int right = Math.Min(shown.Width, (int)Math.Ceiling(text.Area.Right));
        int bottom = Math.Min(shown.Height, (int)Math.Ceiling(text.Area.Bottom));
        int width = right - left;
        int height = bottom - top;
        if (width <= 0 || height <= 0)
        {
            return 0;
        }

        scratch.Fit(width * height);
        Span<bool> ink = scratch.Ink(width * height);
        int inkPixels = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isInk = shown.Difference(bare, left + x, top + y) > InkThreshold;
                ink[(y * width) + x] = isInk;
                inkPixels += isInk ? 1 : 0;
            }
        }

        Sample[] samples = scratch.Samples;
        int count = 0;
        if (inkPixels == 0)
        {
            // No ink: the text is invisible on its background, unless it is scrolled or clipped mostly out of view.
            if (!text.Clipped)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        samples[count++] = new Sample(0, left + x, top + y);
                    }
                }
            }

            return count;
        }

        Span<bool> near = scratch.Near(width * height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!ink[(y * width) + x])
                {
                    continue;
                }

                for (int ny = Math.Max(0, y - RingRadius); ny <= Math.Min(height - 1, y + RingRadius); ny++)
                {
                    int from = (ny * width) + Math.Max(0, x - RingRadius);
                    int to = (ny * width) + Math.Min(width - 1, x + RingRadius);
                    near[from..(to + 1)].Fill(true);
                }
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (near[(y * width) + x])
                {
                    samples[count++] = new Sample(0, left + x, top + y);
                }
            }
        }

        return count;
    }

    // A clip that falls between device pixels (at a UI scale other than 1, a scroller's edge can) leaves its last pixel
    // row or column blending the text with what lies beyond the clip, which is not behind the text. An edge that a clip
    // cut is rounded inwards to the whole pixels inside it; the text's own edges stay as they are.
    // The error banner's card while it shows, and where it is on screen.
    private static (ErrorBannerView View, Rect Area)? ShownBanner(Window window)
    {
        foreach (ErrorBannerView view in window.GetVisualDescendants().OfType<ErrorBannerView>())
        {
            if (view.GetVisualDescendants().OfType<NineSliceFrame>().FirstOrDefault(f => f.Name == "Card") is { IsEffectivelyVisible: true } card)
            {
                return (view, Box(card, window));
            }
        }

        return null;
    }

    private static Rect InsideClips(Rect area, Rect box)
    {
        const double Slack = 0.01;
        double left = area.Left > box.Left + Slack ? Math.Ceiling(area.Left) : area.Left;
        double top = area.Top > box.Top + Slack ? Math.Ceiling(area.Top) : area.Top;
        double right = area.Right < box.Right - Slack ? Math.Floor(area.Right) : area.Right;
        double bottom = area.Bottom < box.Bottom - Slack ? Math.Floor(area.Bottom) : area.Bottom;
        return right > left && bottom > top ? new Rect(left, top, right - left, bottom - top) : default;
    }

    // The part of a control's box that is on screen: its bounds in window coordinates, cut by every clipping ancestor.
    private static Rect VisibleArea(Visual visual, Window window)
    {
        Rect area = Box(visual, window);
        foreach (Visual ancestor in visual.GetVisualAncestors())
        {
            if (ancestor.ClipToBounds)
            {
                area = area.Intersect(Box(ancestor, window));
            }

            if (ReferenceEquals(ancestor, window))
            {
                break;
            }
        }

        return area;
    }

    private static Rect Box(Visual visual, Window window) =>
        visual.TransformToVisual(window) is { } transform ? new Rect(visual.Bounds.Size).TransformToAABB(transform) : default;

    private static double Luminance(Color color) => (0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B);

    private static string Shorten(string text)
    {
        string flat = text.ReplaceLineEndings(" ");
        return flat.Length <= MessageTextLength ? flat : string.Concat(flat.AsSpan(0, MessageTextLength - 1), "…");
    }

    // One pixel behind a text, with the value it is ranked by.
    private readonly record struct Sample(double Key, int X, int Y);

    private sealed record VisibleText(Control Control, string Text, Rect Area, bool Clipped);

    // Ranks samples by value, ties in reading order, so a percentile always lands on the same pixel.
    private sealed class SampleOrder : IComparer<Sample>
    {
        public static readonly SampleOrder Instance = new();

        public int Compare(Sample x, Sample y)
        {
            int byKey = x.Key.CompareTo(y.Key);
            if (byKey != 0)
            {
                return byKey;
            }

            return x.Y != y.Y ? x.Y.CompareTo(y.Y) : x.X.CompareTo(y.X);
        }
    }

    // The pixel buffers, grown to the largest text box seen and reused for every text after.
    private sealed class Scratch
    {
        private bool[] _ink = [];
        private bool[] _near = [];

        public Sample[] Samples { get; private set; } = [];

        public void Fit(int pixels)
        {
            if (_ink.Length >= pixels)
            {
                return;
            }

            int size = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)pixels);
            _ink = new bool[size];
            _near = new bool[size];
            Samples = new Sample[size];
        }

        // The ink mask of a box, filled in by the caller.
        public Span<bool> Ink(int pixels) => _ink.AsSpan(0, pixels);

        // The ring mask of a box, cleared.
        public Span<bool> Near(int pixels)
        {
            Span<bool> near = _near.AsSpan(0, pixels);
            near.Clear();
            return near;
        }
    }
}
