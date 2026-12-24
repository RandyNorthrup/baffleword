// <copyright file="FrameStatesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// Frame states: a state draws its own art when the look ships it, otherwise a tint of the normal art (hover lighter,
/// pressed darker, disabled gray and faded, unavailable gray only), and focus at rest draws the focus art when there is one.
/// </summary>
public sealed class FrameStatesTests
{
    [Theory]
    [InlineData(FrameVisualState.Hover, FrameArt.Hover)]
    [InlineData(FrameVisualState.Pressed, FrameArt.Pressed)]
    [InlineData(FrameVisualState.Disabled, FrameArt.Disabled)]
    [InlineData(FrameVisualState.Unavailable, FrameArt.Disabled)]
    public void AStateWithItsOwnArt_DrawsIt(FrameVisualState state, FrameArt art) =>
        FrameSkin.Choose(state, focused: false, _ => true).Should().Be(art);

    [Theory]
    [InlineData(FrameVisualState.Hover, FrameArt.HoverTint)]
    [InlineData(FrameVisualState.Pressed, FrameArt.PressedTint)]
    [InlineData(FrameVisualState.Disabled, FrameArt.DisabledTint)]
    [InlineData(FrameVisualState.Unavailable, FrameArt.UnavailableTint)]
    public void AStateWithoutArt_FallsBackToItsTint(FrameVisualState state, FrameArt tint) =>
        FrameSkin.Choose(state, focused: false, art => art is FrameArt.Normal or FrameArt.HoverTint or FrameArt.PressedTint or FrameArt.DisabledTint or FrameArt.UnavailableTint)
            .Should().Be(tint);

    [Theory]
    [InlineData(FrameVisualState.Hover)]
    [InlineData(FrameVisualState.Pressed)]
    [InlineData(FrameVisualState.Disabled)]
    [InlineData(FrameVisualState.Unavailable)]
    public void AStateWithNeitherArtNorTint_DrawsTheNormalArt(FrameVisualState state) =>
        FrameSkin.Choose(state, focused: true, art => art == FrameArt.Normal).Should().Be(FrameArt.Normal);

    [Fact]
    public void FocusAtRest_DrawsTheFocusArt_WhenTheLookShipsIt()
    {
        FrameSkin.Choose(FrameVisualState.Normal, focused: true, _ => true).Should().Be(FrameArt.Focus);
        FrameSkin.Choose(FrameVisualState.Normal, focused: true, art => art == FrameArt.Normal).Should().Be(FrameArt.Normal);
        FrameSkin.Choose(FrameVisualState.Normal, focused: false, _ => true).Should().Be(FrameArt.Normal);
    }

    [Fact]
    public void HoverAndPressed_OutrankFocus()
    {
        FrameSkin.Choose(FrameVisualState.Hover, focused: true, _ => true).Should().Be(FrameArt.Hover);
        FrameSkin.Choose(FrameVisualState.Pressed, focused: true, _ => true).Should().Be(FrameArt.Pressed);
    }

    [Fact]
    public void HoverTint_LiftsEveryChannelTowardWhite()
    {
        byte[] pixels = [100, 150, 200, 255];

        FrameTint.Apply(pixels, FrameVisualState.Hover, redFirst: true, premultiplied: false);

        pixels.Should().Equal(Lift(100), Lift(150), Lift(200), 255);

        static byte Lift(int value) => (byte)Math.Round(value + ((255 - value) * FrameTint.HoverLift));
    }

    [Fact]
    public void PressedTint_DarkensEveryChannel_AndKeepsAlpha()
    {
        byte[] pixels = [100, 150, 200, 255, 10, 20, 30, 128];

        FrameTint.Apply(pixels, FrameVisualState.Pressed, redFirst: false, premultiplied: true);

        pixels[0..4].Should().Equal(Darken(100), Darken(150), Darken(200), 255);
        pixels[4..8].Should().Equal(Darken(10), Darken(20), Darken(30), 128);

        static byte Darken(int value) => (byte)Math.Round(value * (1 - FrameTint.PressedDarken));
    }

    [Fact]
    public void DisabledTint_GreysAndFades()
    {
        byte[] pixels = [200, 60, 40, 255];

        FrameTint.Apply(pixels, FrameVisualState.Disabled, redFirst: true, premultiplied: false);

        int spread = pixels[0] - pixels[2];
        spread.Should().BeLessThan(200 - 40, "the color moves toward gray");
        spread.Should().BeGreaterThan(0, "a trace of the color stays");
        pixels[3].Should().Be((byte)Math.Round(255 * FrameTint.DisabledOpacity));
    }

    [Fact]
    public void UnavailableTint_GreysLikeDisabled_WithoutTheFade()
    {
        byte[] disabled = [200, 60, 40, 255, 100, 30, 20, 128];
        byte[] unavailable = [200, 60, 40, 255, 100, 30, 20, 128];

        FrameTint.Apply(disabled, FrameVisualState.Disabled, redFirst: true, premultiplied: false);
        FrameTint.Apply(unavailable, FrameVisualState.Unavailable, redFirst: true, premultiplied: false);

        unavailable.Should().Equal(disabled[0], disabled[1], disabled[2], 255, disabled[4], disabled[5], disabled[6], 128);
    }

    [Fact]
    public void Tints_RespectPremultipliedAlpha_AndTheChannelOrder()
    {
        // Premultiplied color can never exceed its alpha, even when lifted toward white.
        byte[] premultiplied = [120, 120, 120, 128];
        FrameTint.Apply(premultiplied, FrameVisualState.Hover, redFirst: true, premultiplied: true);
        premultiplied[0..3].Should().OnlyContain(c => c <= 128);

        // Gray is weighted by luminance, so swapping red and blue in a BGRA buffer gives the same gray as RGBA.
        byte[] rgba = [200, 60, 40, 255];
        byte[] bgra = [40, 60, 200, 255];
        FrameTint.Apply(rgba, FrameVisualState.Disabled, redFirst: true, premultiplied: false);
        FrameTint.Apply(bgra, FrameVisualState.Disabled, redFirst: false, premultiplied: false);
        bgra.Should().Equal(rgba[2], rgba[1], rgba[0], rgba[3]);
    }

    [Fact]
    public void TheNormalState_AndTransparentPixels_AreLeftAlone()
    {
        byte[] pixels = [100, 150, 200, 255, 0, 0, 0, 0];

        FrameTint.Apply(pixels, FrameVisualState.Normal, redFirst: true, premultiplied: false);
        pixels.Should().Equal(100, 150, 200, 255, 0, 0, 0, 0);

        FrameTint.Apply(pixels, FrameVisualState.Hover, redFirst: true, premultiplied: true);
        pixels[4..8].Should().Equal(0, 0, 0, 0);
    }

    [Fact]
    public void Tint_RejectsPartialPixels()
    {
        Action act = () => FrameTint.Apply(new byte[6], FrameVisualState.Hover, redFirst: true, premultiplied: false);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void PngHeader_ReadsTheSize_AndRejectsOtherFiles()
    {
        byte[] head =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x06, 0x00, 0x00, 0x00, 0x04, 0x00,
        ];

        PngHeader.TryParse(head, out Avalonia.PixelSize size).Should().BeTrue();
        size.Should().Be(new Avalonia.PixelSize(1536, 1024));

        byte[] jpeg = [.. head];
        jpeg[0] = 0xFF;
        PngHeader.TryParse(jpeg, out _).Should().BeFalse("only PNG art is read");
        PngHeader.TryParse(head.AsSpan(0, 20), out _).Should().BeFalse("a cut-off header has no size");
    }
}
