// <copyright file="UiScaleRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using SkiaSharp;
using Xunit;

/// <summary>
/// On real screens: every screen, the title included, is laid out at the Steam Deck's height and drawn at the
/// window's UI scale, the player's UI size changes it at once, and frames compose at the scaled device pixels.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class UiScaleRenderTests
{
    private static readonly SKColor _face = new(0x3C, 0x7A, 0x3C);

    [Theory(Timeout = 60_000)]
    [InlineData("09-settings", 1280, 800, 1.0)]
    [InlineData("09-settings", 1920, 1080, 1.35)]
    [InlineData("06-high-scores", 2560, 1440, 1.8)]
    [InlineData("01c-play-hub", 3840, 2160, 2.7)]
    public async Task EveryScreen_IsDrawnAtTheWindowsUiScale(string screenId, int width, int height, double scale)
    {
        (double Drawn, double LayoutHeight, double FramePixels) result = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == screenId).Create(ThemeVariant.Light);
                Window window = RenderHost.Show(view, ThemeVariant.Light, width, height);
                try
                {
                    Matrix shown = view.TransformToVisual(window) ?? Matrix.Identity;
                    NineSliceFrame frame = RenderHost.Find<NineSliceFrame>(view);
                    return (shown.M11, view.Bounds.Height, UiScaleHost.DevicePixelsPerUnit(frame));
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        result.Drawn.Should().BeApproximately(scale, 1e-6);
        result.LayoutHeight.Should().BeApproximately(height / scale, 0.01, "the screen is laid out at the window's height over the scale");
        result.FramePixels.Should().BeApproximately(scale, 1e-6, "frames compose at the device pixels they are drawn at");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheTitlesMenu_ScalesWithEveryOtherScreen_WithNoStepsOfItsOwn()
    {
        (double Deck, double FullHd, double FourK) widths = await RenderHost.Session.Dispatch(
            () => (MenuWidth(1280, 800), MenuWidth(1920, 1080), MenuWidth(3840, 2160)),
            TestContext.Current.CancellationToken);

        widths.Deck.Should().BeApproximately(374, 0.5, "the menu is sized for the Steam Deck");
        widths.FullHd.Should().BeApproximately(374 * 1.35, 0.5, "full HD draws it at the one UI scale");
        widths.FourK.Should().BeApproximately(374 * 2.7, 0.5);
    }

    [Fact(Timeout = 60_000)]
    public async Task ThePlayersUiSize_ChangesTheScaleAtOnce_WithinTheRoomTheWindowHas()
    {
        (double Auto, double Hundred, double OneFifty, double OneFiftyOnTheDeck) scales = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == "09-settings").Create(ThemeVariant.Dark);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1920, 1080);
                try
                {
                    var host = (UiScaleHost)window.Content!;
                    double auto = Scale(view, window);
                    host.UiSize = UiSize.Percent100;
                    RenderHost.Pump();
                    double hundred = Scale(view, window);
                    host.UiSize = UiSize.Percent150;
                    RenderHost.Pump();
                    double oneFifty = Scale(view, window);
                    window.Width = 1280;
                    window.Height = 800;
                    RenderHost.Pump();
                    return (auto, hundred, oneFifty, Scale(view, window));
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        scales.Auto.Should().BeApproximately(1.35, 1e-6);
        scales.Hundred.Should().BeApproximately(1.0, 1e-6);
        scales.OneFifty.Should().BeApproximately(1.5, 1e-6);
        scales.OneFiftyOnTheDeck.Should().BeApproximately(800.0 / 600, 1e-6, "no scale lays a screen out smaller than 800 x 600");
    }

    // At a UI scale other than 1, layout's whole units fall between device pixels. A frame's pieces and its
    // tiled repeats must still meet on whole device pixels, or every frame shows faint seams of what is behind it.
    [Theory(Timeout = 60_000)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public async Task AFramesPiecesAndRepeats_MeetWithoutSeams_AtAFractionalUiScale(int width, int height)
    {
        (int Seams, int Read) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using FrameSkin skin = SolidSkin(_face);
                var frame = new NineSliceFrame
                {
                    Skin = skin,
                    Width = 301,
                    Height = 203,
                    Margin = new Thickness(37, 29, 0, 0),
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                };
                var page = new Panel { Background = Brushes.White, Children = { frame } };
                Window window = RenderHost.Show(page, ThemeVariant.Light, width, height);
                try
                {
                    RenderHost.Pump(3);
                    return SeamsIn(frame, window);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Read.Should().BeGreaterThan(50_000);
        result.Seams.Should().Be(0, "the pieces and their repeats meet on whole device pixels, so nothing behind the frame shows through");
    }

    // A frame that moves (a scrolled page, a card that pops) is not drawn again: the picture it drew where it was is
    // moved, and lands between device pixels.
    [Theory(Timeout = 60_000)]
    [InlineData(1920, 1080, 0, 0, 1)]
    [InlineData(1920, 1080, 0, 7, 1)]
    [InlineData(2560, 1440, 0, 13, 1)]
    [InlineData(1280, 800, 0.4, 0.5, 1)]
    [InlineData(1920, 1080, 0.3, 0.2, 1.07)]
    public async Task AFrameThatMoves_ShowsNoSeams(int width, int height, double x, double y, double pop)
    {
        (int Seams, int Read) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using FrameSkin skin = SolidSkin(_face);
                var frame = new NineSliceFrame { Skin = skin, Width = 301, Height = 203 };
                var moved = new Panel
                {
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                    Margin = new Thickness(37, 29, 0, 0),
                    Children = { frame },
                };
                Window window = RenderHost.Show(new Panel { Background = Brushes.White, Children = { moved } }, ThemeVariant.Light, width, height);
                try
                {
                    RenderHost.Pump(3);
                    _ = RawFrame.Capture(window);
                    moved.RenderTransform = new MatrixTransform(Matrix.CreateScale(pop, pop) * Matrix.CreateTranslation(x, y));

                    RenderHost.Pump(3);
                    return SeamsIn(frame, window);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Read.Should().BeGreaterThan(50_000);
        result.Seams.Should().Be(0, "nothing behind a frame shows between its pieces wherever it is moved to");
    }

    // The results' ribbon stretches its band between two end caps, whose ends fall between device pixels at most sizes.
    [Theory(Timeout = 60_000)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public async Task ARibbonsBandAndCaps_MeetWithoutSeams(int width, int height)
    {
        (int Seams, int Read) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using Avalonia.Media.Imaging.Bitmap art = SolidArt(_face);
                var ribbon = new RibbonBanner
                {
                    Art = new RibbonArt(art, 21, 22, Colors.White),
                    RibbonHeight = 97,
                    Width = 401,
                    Margin = new Thickness(37, 29, 0, 0),
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                };
                Window window = RenderHost.Show(new Panel { Background = Brushes.White, Children = { ribbon } }, ThemeVariant.Light, width, height);
                try
                {
                    RenderHost.Pump(3);
                    return SeamsIn(ribbon, window);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Read.Should().BeGreaterThan(30_000);
        result.Seams.Should().Be(0, "nothing behind the ribbon shows between its band and its caps");
    }

    // Counts the device pixels inside a control, two pixels clear of its outer edge, that are not the face's color.
    private static (int Seams, int Read) SeamsIn(Control frame, Window window)
    {
        RawFrame shown = RawFrame.Capture(window);
        Rect box = new Rect(frame.Bounds.Size).TransformToAABB(frame.TransformToVisual(window) ?? Matrix.Identity);
        int seams = 0;
        int read = 0;
        for (int y = (int)Math.Ceiling(box.Top) + 2; y < (int)Math.Floor(box.Bottom) - 2; y++)
        {
            for (int x = (int)Math.Ceiling(box.Left) + 2; x < (int)Math.Floor(box.Right) - 2; x++)
            {
                Color pixel = shown.Pixel(x, y);
                read++;
                if (Math.Abs(pixel.R - _face.Red) + Math.Abs(pixel.G - _face.Green) + Math.Abs(pixel.B - _face.Blue) > 6)
                {
                    seams++;
                }
            }
        }

        return (seams, read);
    }

    private static double Scale(Visual view, Visual window) => (view.TransformToVisual(window) ?? Matrix.Identity).M11;

    private static double MenuWidth(int width, int height)
    {
        Control view = Screens.All.Single(s => s.Id == "01-main-menu").Create(ThemeVariant.Light);
        Window window = RenderHost.Show(view, ThemeVariant.Light, width, height);
        try
        {
            StackPanel menu = RenderHost.Find<StackPanel>(view, panel => panel.Name == "Menu");
            Rect shown = new Rect(menu.Bounds.Size).TransformToAABB(menu.TransformToVisual(window) ?? Matrix.Identity);
            return shown.Width;
        }
        finally
        {
            window.Close();
        }
    }

    // A 64 x 64 skin of one color at 2x, with 16 px insets, its edges and center tiled: every cut and repeat is a place
    // a seam could show.
    private static FrameSkin SolidSkin(SKColor color) =>
        new(LookFrameSlot.Card, new Dictionary<FrameArt, IImage> { [FrameArt.Normal] = SolidArt(color) }, new PixelSize(64, 64), new Thickness(16), new LookFramePadding(default, default), 2, FrameFill.Tile, FrameFill.Tile);

    // A 64 x 64 picture of one color.
    private static Avalonia.Media.Imaging.Bitmap SolidArt(SKColor color)
    {
        using var art = new SKBitmap(64, 64, SKColorType.Rgba8888, SKAlphaType.Premul);
        art.Erase(color);
        using SKData png = art.Encode(SKEncodedImageFormat.Png, 100);
        using Stream stream = png.AsStream();
        return new Avalonia.Media.Imaging.Bitmap(stream);
    }
}
