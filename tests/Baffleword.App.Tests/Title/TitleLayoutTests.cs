// <copyright file="TitleLayoutTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Title;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Title;
using Baffleword.Fx.Scenes;
using Xunit;

/// <summary>
/// The title's sprites are framed with the crop the title scene is drawn with: the painting is composed one
/// drift margin larger than the screen, cover-cropped around its safe area, and the screen shows its middle. A sprite
/// away from the edges sits on the painting where the layout puts it; when the crop cuts an edge a sprite is pinned to,
/// the sprite moves inward just enough to keep its designed overflow and a 16-pixel margin; the logo keeps that margin
/// from the top and shrinks rather than come lower than designed.
/// </summary>
public sealed class TitleLayoutTests
{
    private const double Near = 0.01;

    private static readonly PixelSize _layout = new(1536, 1024);

    // The shipped tabletop's layout: its safe area, centered a twentieth of a pixel above the middle, and a drift of
    // 0.6 % of the screen's width.
    private static readonly SceneLayout _scene = SceneLayout.Default;

    [Fact]
    public void AtThreeByTwo_TheScreenShowsThePaintingInsideItsDriftMargin_AndSpritesAwayFromTheEdgesSitOnIt()
    {
        // 768 x 512 has a 7 px drift margin: the painting is composed at 782 x 526, which it covers at 526 / 1024 of
        // its size (losing a little of its sides), and the screen shows its middle, from 7 px in on every side.
        TitleLayout layout = TitleLayout.For(_layout, _scene, new Size(768, 512), 1);
        double scale = 526.0 / 1024;
        double left = ((1536 - (782 / scale)) / 2) + (7 / scale);
        double top = 7 / scale;

        layout.Scale.Should().BeApproximately(scale, 1e-6, "the screen shows the painting a little larger than 768 / 1536");
        ((double)layout.Crop.Source.X).Should().BeApproximately(left, Near);
        ((double)layout.Crop.Source.Y).Should().BeApproximately(top, Near);
        (1536.0 - layout.Crop.Source.Right).Should().BeApproximately(left, Near, "the safe area is centered across the layout");
        (1024.0 - layout.Crop.Source.Bottom).Should().BeApproximately(top, Near);

        // Away from the edges: exactly where the layout puts it on the painting.
        var middle = new Rect(600, 500, 200, 150);
        layout.Shift(middle, TitleEdges.Left | TitleEdges.Bottom).Should().Be(default(Vector));
        Rect shown = layout.ToScreen(middle, default);
        shown.X.Should().BeApproximately((600 - left) * scale, Near);
        shown.Y.Should().BeApproximately((500 - top) * scale, Near);
        shown.Width.Should().BeApproximately(200 * scale, Near);
        shown.Height.Should().BeApproximately(150 * scale, Near);

        // 37 px from the side (more than the 20 px cut and the 16 px margin): stays. Designed to run 32 px past the
        // top: moves down by the cut, keeping that overflow.
        Vector corner = layout.Shift(new Rect(37, -32, 275, 272), TitleEdges.Left | TitleEdges.Top);
        corner.X.Should().Be(0);
        corner.Y.Should().BeApproximately(top, Near);

        // The logo's 41 px top margin is more than the cut and 16 px: it stays where it was designed.
        Rect logo = layout.LogoToScreen(new Rect(300, 41, 928, 300), TitleEdges.Top);
        logo.Y.Should().BeApproximately((41 - top) * scale, Near);
        logo.Height.Should().BeApproximately(300 * scale, Near);
    }

    [Fact]
    public void AtFourByThree_SpotsNearACroppedSide_KeepAMargin_AndSpotsAwayFromItStayPut()
    {
        // 1024 x 768 (a 9 px drift margin, the painting composed at 1042 x 786) shows x 101.0 to 1435.0 of the layout.
        TitleLayout layout = TitleLayout.For(_layout, _scene, new Size(1024, 768), 1);
        double scale = 786.0 / 1024;
        double left = layout.Crop.Source.X;
        double right = layout.Crop.Source.Right;
        left.Should().BeApproximately(((1536 - (1042 / scale)) / 2) + (9 / scale), Near);
        left.Should().BeApproximately(100.97, Near);

        // 37 px from the edge: moves in to keep 16 px from the visible edge.
        layout.Shift(new Rect(37, -32, 275, 272), TitleEdges.Left | TitleEdges.Top).X.Should().BeApproximately(left + 16 - 37, 1e-6);

        // Designed to run 62 px past the edge: keeps exactly that overflow.
        layout.Shift(new Rect(-62, 235, 290, 270), TitleEdges.Left).X.Should().BeApproximately(left, 1e-6);

        // 280 px from the edge: far enough to stay where it is.
        layout.Shift(new Rect(280, 666, 228, 248), TitleEdges.Left | TitleEdges.Bottom).Should().Be(default(Vector));

        // 9 px from the right edge (less than the margin): keeps its own 9 px.
        layout.Shift(new Rect(1292, -188, 235, 433), TitleEdges.Right | TitleEdges.Top).X.Should().BeApproximately(-(1536 - right), 1e-6);

        // Unpinned: never moves.
        layout.Shift(new Rect(30, 300, 100, 100), TitleEdges.None).Should().Be(default(Vector));
    }

    [Fact]
    public void AtSixteenByNine_TopAndBottomSpotsMoveIn_AndTheLogoShrinksAboutItsTopCentre()
    {
        // 1280 x 720 (an 11 px drift margin, the painting composed at 1302 x 742) shows y 87.2 to 936.6 of the layout.
        TitleLayout layout = TitleLayout.For(_layout, _scene, new Size(1280, 720), 1);
        double top = layout.Crop.Source.Y;
        double bottom = layout.Crop.Source.Bottom;
        top.Should().BeApproximately(87.25, Near);
        bottom.Should().BeApproximately(936.65, Near);

        // Runs 188 px past the top on purpose: moves down by the whole cut, keeping that overflow.
        layout.Shift(new Rect(1292, -188, 235, 433), TitleEdges.Right | TitleEdges.Top).Y.Should().BeApproximately(top, 1e-3);

        // 17 px from the bottom: moves up to keep 16 px from the visible bottom.
        Vector up = layout.Shift(new Rect(1358, 819, 125, 188), TitleEdges.Right | TitleEdges.Bottom);
        (1007 + up.Y).Should().BeApproximately(bottom - 16, 1e-3);

        // The logo keeps 16 px below the visible top, and its bottom where it was designed (341).
        Rect logo = layout.LogoToScreen(new Rect(300, 41, 928, 300), TitleEdges.Top);
        double scale = layout.Scale;
        logo.Top.Should().BeApproximately(16 * scale, 1e-3);
        logo.Bottom.Should().BeApproximately((341 - top) * scale, 1e-3);
        ((logo.Center.X / scale) + layout.Crop.Source.X).Should().BeApproximately(764, 1e-3, "it shrinks about its top center");
        (logo.Width / logo.Height).Should().BeApproximately(928.0 / 300, 1e-6, "it keeps its shape");
    }

    [Fact]
    public void AtSixteenByTen_TheLogoMovesDownJustEnoughForItsMargin()
    {
        // 1280 x 800 (the Steam Deck) shows y 40.1 to 983.8: the logo's 41 px top margin leaves 1, so it keeps 16 and
        // shrinks a little.
        TitleLayout layout = TitleLayout.For(_layout, _scene, new Size(1280, 800), 1);
        Rect logo = layout.LogoToScreen(new Rect(300, 41, 928, 300), TitleEdges.Top);

        double top = layout.Crop.Source.Y;
        top.Should().BeApproximately(40.06, Near);
        (logo.Top / layout.Scale).Should().BeApproximately(16, 1e-3);
        (logo.Height / layout.Scale).Should().BeApproximately(341 - (top + 16), 1e-3);
    }

    [Fact]
    public void OnAScaledDisplay_TheTitleKeepsTheSameFrame()
    {
        // At 150 % the painting is composed in device pixels, rounded up to whole ones: the frame moves by less than a
        // hundredth of a layout pixel.
        TitleLayout plain = TitleLayout.For(_layout, _scene, new Size(1280, 800), 1);
        TitleLayout scaled = TitleLayout.For(_layout, _scene, new Size(1280, 800), 1.5);

        scaled.Scale.Should().BeApproximately(plain.Scale, 1e-4);
        ((double)scaled.Crop.Source.X).Should().BeApproximately(plain.Crop.Source.X, Near);
        ((double)scaled.Crop.Source.Y).Should().BeApproximately(plain.Crop.Source.Y, Near);
    }
}
