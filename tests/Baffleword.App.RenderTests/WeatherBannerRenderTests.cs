// <copyright file="WeatherBannerRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Xunit;

/// <summary>
/// The weather's banner in the Arcade's combo rail keeps its text inside its card at every window size and
/// UI size, in the menu look and a weather world's: its icon, title and line lie within the card's inner bounds (the
/// card less its rim as drawn), every line laid out within the space it was given, so no word runs onto the card's rim
/// and no line onto its bottom frame.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class WeatherBannerRenderTests
{
    private const double Tolerance = 0.5;

    // A face pixel differs from the card's center by at most this much over the three channels (the paper's grain).
    private const int FaceTolerance = 45;

    private static readonly string[] _events = ["golden-hour", "blizzard", "eruption", "thunderstorm", "wind-gust", "flood"];
    private static readonly string?[] _looks = [null, "storm-coast"];

    // The rim is scanned along these lines, offset in pixels from the row through the icon's middle (the sides) or the
    // card's middle column (the top and the bottom).
    private static readonly int[] _lines = [-12, -9, -6, -3, 0, 3, 6, 9, 12];

    /// <summary>Gets the window sizes and UI sizes the banner is laid out at.</summary>
    public static TheoryData<int, int, UiSize> Sizes => new()
    {
        { 800, 600, UiSize.Auto },
        { 1280, 800, UiSize.Auto },
        { 1920, 1080, UiSize.Auto },
        { 1920, 1080, UiSize.Percent150 },
        { 3840, 2160, UiSize.Auto },
    };

    [Theory(Timeout = 600_000)]
    [MemberData(nameof(Sizes))]
    public async Task EveryEventsBanner_KeepsItsTextInsideItsCard(int width, int height, UiSize uiSize)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach ((string? look, string weather, ThemeVariant theme) in _looks.SelectMany(look => _events.SelectMany(weather => RenderHost.Themes.Select(theme => (look, weather, theme)))))
                {
                    if (look is not null)
                    {
                        HeadlessTestApp.Looks.ShowLook(look);
                    }

                    var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns("[]", "[{ \"event\": \"" + weather + "\", \"at\": 2 }]"));
                    ArcadeGameView view = stage.Game();
                    var game = (ArcadeGameViewModel)view.DataContext!;
                    Window window = RenderHost.Show(view, theme, width, height, uiSize);
                    try
                    {
                        RenderHost.Pump();
                        stage.PlayFor(game, TimeSpan.FromSeconds(2.5));
                        RenderHost.Pump(4);
                        string name = string.Create(CultureInfo.InvariantCulture, $"{weather} in {look ?? "the menu look"} {width}x{height} {uiSize} {RenderHost.Name(theme)}");
                        ArcadeWeatherBanner banner = view.GetVisualDescendants().OfType<ArcadeWeatherBanner>().Single();
                        if (!banner.IsEffectivelyVisible)
                        {
                            found.Add($"{name}: the banner doesn't show");
                            continue;
                        }

                        NineSliceFrame card = banner.GetVisualDescendants().OfType<NineSliceFrame>().Single(f => f.Name == "Card");
                        Rect icon = InWindow(banner.GetVisualDescendants().OfType<Image>().Single(i => i.Name == "Icon"), window);
                        Rect outer = InWindow(card, window);
                        Thickness rim = DrawnRim(RawFrame.Capture(window), outer, icon.Center.Y);
                        Rect inner = outer.Deflate(rim);
                        foreach (TextBlock text in banner.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible))
                        {
                            // The text as it is laid out to draw: every wrapped line, as wide and as tall as it is drawn.
                            var drawn = new Rect(0, 0, text.TextLayout.Width, text.TextLayout.Height);
                            Rect shown = InWindow(text, drawn, window);
                            Expect(found, name, Inside(inner, shown), $"'{text.Text}' at {shown} lies inside the card's inner bounds {inner} (card {outer}, rim {rim})");
                            Expect(found, name, text.TextLayout.Height <= text.Bounds.Height + Tolerance, $"'{text.Text}' is laid out within its height ({text.TextLayout.Height:F1} in {text.Bounds.Height:F1})");
                        }

                        Expect(found, name, Inside(inner, icon), $"the icon {icon} lies inside the card's inner bounds {inner}");
                        if (weather is "thunderstorm" or "flood" or "wind-gust")
                        {
                            RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"weather-banner/{width}x{height}-{uiSize}/{RenderHost.Name(theme)}-{look ?? "tabletop"}-{weather}.png"));
                        }
                    }
                    finally
                    {
                        window.Close();
                        game.Dispose();
                        HeadlessTestApp.Looks.Show(LookContext.Menus);
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    // The card's rim as it is drawn: from each edge inward to the first pixel of the card's face (the color at its center,
    // beside the icon, where nothing is written), across rows by the icon's middle for the sides and down columns by the
    // card's middle for the top and the bottom, the least of those runs. A weather's particles over the card (a
    // blizzard's snow) or a glyph on a line only lengthen that line's run, so the least is the rim itself; the face is the
    // middle color of the pixels beside the icon for the same reason.
    private static Thickness DrawnRim(RawFrame frame, Rect card, double iconMiddle)
    {
        int row = (int)iconMiddle;
        int column = (int)card.Center.X;
        Color face = Median(_lines.Select(d => frame.Pixel(column + d, row)).ToArray());
        int left = (int)Math.Ceiling(card.Left);
        int right = (int)Math.Floor(card.Right) - 1;
        int top = (int)Math.Ceiling(card.Top);
        int bottom = (int)Math.Floor(card.Bottom) - 1;
        int Run(Func<int, Color> at, int length)
        {
            for (int i = 0; i < length; i++)
            {
                Color pixel = at(i);
                if (Math.Abs(pixel.R - face.R) + Math.Abs(pixel.G - face.G) + Math.Abs(pixel.B - face.B) <= FaceTolerance)
                {
                    return i;
                }
            }

            return length;
        }

        int Least(Func<int, int, Color> at, int length) => _lines.Min(d => Run(i => at(d, i), length));

        return new Thickness(
            Least((d, i) => frame.Pixel(left + i, row + d), column - left),
            Least((d, i) => frame.Pixel(column + d, top + i), row - top),
            Least((d, i) => frame.Pixel(right - i, row + d), right - column),
            Least((d, i) => frame.Pixel(column + d, bottom - i), bottom - row));
    }

    private static Color Median(Color[] colors)
    {
        byte Middle(Func<Color, byte> channel) => colors.Select(channel).Order().ElementAt(colors.Length / 2);
        return Color.FromRgb(Middle(c => c.R), Middle(c => c.G), Middle(c => c.B));
    }

    private static Rect InWindow(Control control, Window window) => InWindow(control, new Rect(control.Bounds.Size), window);

    private static Rect InWindow(Visual from, Rect rect, Window window) =>
        rect.TransformToAABB(from.TransformToVisual(window) ?? throw new InvalidOperationException("Not in the window."));

    private static bool Inside(Rect outer, Rect inner) =>
        inner.Left >= outer.Left - Tolerance && inner.Top >= outer.Top - Tolerance
        && inner.Right <= outer.Right + Tolerance && inner.Bottom <= outer.Bottom + Tolerance;

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add($"{name}: {what}");
        }
    }
}
