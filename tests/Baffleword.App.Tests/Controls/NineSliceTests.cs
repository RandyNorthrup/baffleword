// <copyright file="NineSliceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Controls;

using Avalonia;
using Avalonia.Media.Imaging;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// The 9-slice geometry: corners keep their size, edges and center fill, frames smaller than their corners shrink the
/// corners evenly, every cut lands on a device pixel, and tiled pieces repeat at the art's own size, on whole device
/// pixels.
/// </summary>
public sealed class NineSliceTests
{
    // A 2x frame: 96 x 64 image pixels with 20/16 px insets, so 10 x 8 dip corners.
    private static readonly Size _image = new(96, 64);
    private static readonly Thickness _insets = new(20, 16, 20, 16);

    [Fact]
    public void AFrameThatFits_KeepsItsCornersAtTheirSize_AndStretchesTheRest()
    {
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(200, 100), FrameFill.Stretch, FrameFill.Stretch, 1);

        pieces.Select(p => p.Region).Should().Equal(Enum.GetValues<NineSliceRegion>());
        Piece(pieces, NineSliceRegion.TopLeft).Destination.Should().Be(new Rect(0, 0, 10, 8));
        Piece(pieces, NineSliceRegion.TopLeft).Source.Should().Be(new Rect(0, 0, 20, 16));
        Piece(pieces, NineSliceRegion.BottomRight).Destination.Should().Be(new Rect(190, 92, 10, 8));
        Piece(pieces, NineSliceRegion.BottomRight).Source.Should().Be(new Rect(76, 48, 20, 16));
        Piece(pieces, NineSliceRegion.Top).Destination.Should().Be(new Rect(10, 0, 180, 8));
        Piece(pieces, NineSliceRegion.Left).Destination.Should().Be(new Rect(0, 8, 10, 84));
        Piece(pieces, NineSliceRegion.Center).Destination.Should().Be(new Rect(10, 8, 180, 84));
        Piece(pieces, NineSliceRegion.Center).Source.Should().Be(new Rect(20, 16, 56, 32));
        pieces.Should().OnlyContain(p => !p.IsTiled, "stretched pieces draw once");
    }

    [Fact]
    public void ThePieces_CoverTheFrameExactly_WithNoGapsOrOverlaps()
    {
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(157.3, 71.6), FrameFill.Stretch, FrameFill.Stretch, 1.25);

        double area = pieces.Sum(p => p.Destination.Width * p.Destination.Height);
        double width = NineSlice.Snap(157.3, 1.25);
        double height = NineSlice.Snap(71.6, 1.25);
        area.Should().BeApproximately(width * height, 1e-6);
        foreach (NineSlicePiece a in pieces)
        {
            foreach (NineSlicePiece b in pieces.Where(b => b.Region > a.Region))
            {
                Rect overlap = a.Destination.Intersect(b.Destination);
                (overlap.Width * overlap.Height).Should().Be(0, $"{a.Region} and {b.Region} must not overlap");
            }
        }
    }

    [Theory]
    [InlineData(10, 100, 0.5)]
    [InlineData(5, 100, 0.25)]
    [InlineData(200, 12, 0.75)]
    [InlineData(10, 4, 0.25)]
    public void AFrameSmallerThanItsCorners_ShrinksEveryCornerByTheSameFactor(double width, double height, double expected)
    {
        // The corners need 20 x 16 dips together; the tighter direction decides.
        NineSlice.CornerShrink(_insets, 2, new Size(width, height)).Should().BeApproximately(expected, 1e-9);

        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(width, height), FrameFill.Stretch, FrameFill.Stretch, 1);
        Rect topLeft = Piece(pieces, NineSliceRegion.TopLeft).Destination;
        topLeft.Width.Should().BeApproximately(NineSlice.Snap(10 * expected, 1), 1e-9);
        topLeft.Height.Should().BeApproximately(NineSlice.Snap(8 * expected, 1), 1e-9);
        pieces.Max(p => p.Destination.Right).Should().BeApproximately(NineSlice.Snap(width, 1), 1e-9, "the corners meet inside the frame");
        pieces.Max(p => p.Destination.Bottom).Should().BeApproximately(NineSlice.Snap(height, 1), 1e-9);
        pieces.Should().OnlyContain(p => p.Destination.Width >= 0 && p.Destination.Height >= 0);
    }

    [Fact]
    public void AFrameExactlyAsSmallAsItsCorners_DrawsOnlyTheCorners()
    {
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(20, 16), FrameFill.Stretch, FrameFill.Stretch, 1);

        pieces.Select(p => p.Region).Should().BeEquivalentTo([NineSliceRegion.TopLeft, NineSliceRegion.TopRight, NineSliceRegion.BottomLeft, NineSliceRegion.BottomRight]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    public void EveryCut_LandsOnADevicePixel_AtEveryDisplayScale(double pixelScale)
    {
        foreach (Size size in new[] { new Size(123.4, 57.9), new Size(301.1, 33.3), new Size(17.3, 211.7) })
        {
            IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, size, FrameFill.Stretch, FrameFill.Stretch, pixelScale);
            foreach (NineSlicePiece piece in pieces)
            {
                foreach (double edge in new[] { piece.Destination.Left, piece.Destination.Top, piece.Destination.Right, piece.Destination.Bottom })
                {
                    double devicePixels = edge * pixelScale;
                    devicePixels.Should().BeApproximately(Math.Round(devicePixels), 1e-9, $"{piece.Region} at {pixelScale}x on {size}");
                }
            }
        }
    }

    [Theory]
    [InlineData(0.49, 1, 0)]
    [InlineData(0.5, 1, 1)]
    [InlineData(10.3, 1.25, 10.4)]
    [InlineData(10.3, 1.5, 10)]
    [InlineData(10.5, 1.5, 10 + (2.0 / 3))]
    [InlineData(7.26, 2, 7.5)]
    public void Snap_RoundsALengthToTheNearestDevicePixel(double value, double pixelScale, double expected) =>
        NineSlice.Snap(value, pixelScale).Should().BeApproximately(expected, 1e-9);

    [Fact]
    public void TiledEdgesAndCentre_RepeatAtTheArtsOwnSize()
    {
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(200, 100), FrameFill.Tile, FrameFill.Tile, 1);

        // The source edge is 56 x 16 image pixels: 28 x 8 dips at 2x.
        Piece(pieces, NineSliceRegion.Top).Tile.Should().Be(new Size(28, 8));
        Piece(pieces, NineSliceRegion.Left).Tile.Should().Be(new Size(10, 16));
        Piece(pieces, NineSliceRegion.Center).Tile.Should().Be(new Size(28, 16));
        Piece(pieces, NineSliceRegion.TopLeft).IsTiled.Should().BeFalse("corners are never tiled");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void ATiledPiece_RepeatsOnWholeDevicePixels_SoItsRepeatsMeetWithoutASeam(double pixelScale)
    {
        // A 31 px high center of 2x art is 15.5 dips: half a pixel at 1x, which would blend each seam with the scene.
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(new Size(96, 63), _insets, 2, new Size(200, 100), FrameFill.Tile, FrameFill.Tile, pixelScale);

        foreach (NineSlicePiece piece in pieces.Where(p => p.IsTiled))
        {
            foreach (double length in new[] { piece.Tile.Width, piece.Tile.Height })
            {
                (length * pixelScale).Should().BeApproximately(Math.Round(length * pixelScale), 1e-9, $"{piece.Region} repeats on whole device pixels at {pixelScale}x");
            }
        }

        Piece(pieces, NineSliceRegion.Center).Tile.Height.Should().BeApproximately(15.5, 0.5 / pixelScale, "the repeat stays the art's own size, to the nearest device pixel");
    }

    [Fact]
    public void TilingThatWouldNeedTooManyRepeats_StretchesInstead()
    {
        // A 1 x 1 pixel center over a large frame would need far more than the maximum repeats.
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(new Size(3, 3), new Thickness(1), 1, new Size(400, 400), FrameFill.Stretch, FrameFill.Tile, 1);

        Piece(pieces, NineSliceRegion.Center).IsTiled.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void Layout_RejectsAScaleThatIsNotPositive(double scale)
    {
        Action image = () => NineSlice.Layout(_image, _insets, scale, new Size(10, 10), FrameFill.Stretch, FrameFill.Stretch, 1);
        Action device = () => NineSlice.Layout(_image, _insets, 2, new Size(10, 10), FrameFill.Stretch, FrameFill.Stretch, scale);

        image.Should().Throw<ArgumentOutOfRangeException>();
        device.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(1, BitmapInterpolationMode.LowQuality)]
    [InlineData(1.5, BitmapInterpolationMode.LowQuality)]
    [InlineData(0.75, BitmapInterpolationMode.MediumQuality)]
    public void TwoXArt_AtHalfSizeOrLarger_DrawsWithPlainLinearFiltering_AndShrunkFurtherWithMipmaps(double pixelScale, BitmapInterpolationMode corners)
    {
        // The corners of 2x art are drawn at half size at 1x, larger above it and smaller below it.
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(200, 100), FrameFill.Stretch, FrameFill.Stretch, pixelScale);

        NineSlice.FilterFor(Piece(pieces, NineSliceRegion.TopLeft), pixelScale).Should().Be(corners);
    }

    [Fact]
    public void ACentreSquashedBelowHalfSize_IsFilteredWithMipmaps()
    {
        // The center's 32 image pixels of height are squashed into 4 dips: an eighth of their size.
        IReadOnlyList<NineSlicePiece> pieces = NineSlice.Layout(_image, _insets, 2, new Size(200, 20), FrameFill.Stretch, FrameFill.Stretch, 1);

        NineSlice.FilterFor(Piece(pieces, NineSliceRegion.Center), 1).Should().Be(BitmapInterpolationMode.MediumQuality);
        NineSlice.FilterFor(Piece(pieces, NineSliceRegion.TopLeft), 1).Should().Be(BitmapInterpolationMode.LowQuality);
    }

    [Fact]
    public void AnEmptyFrame_HasNoPieces() =>
        NineSlice.Layout(_image, _insets, 2, new Size(0, 50), FrameFill.Stretch, FrameFill.Stretch, 1).Should().BeEmpty();

    private static NineSlicePiece Piece(IReadOnlyList<NineSlicePiece> pieces, NineSliceRegion region) => pieces.Single(p => p.Region == region);
}
