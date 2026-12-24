// <copyright file="JpegHeaderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// A scene painting may be a JPEG, and the catalog reads its size from the frame header without decoding it:
/// baseline and progressive frames, after any number of other segments and fill bytes; anything else is not a JPEG.
/// </summary>
public sealed class JpegHeaderTests
{
    private static readonly byte[] _soi = [0xFF, 0xD8];

    [Fact]
    public void TheShippedScenes_AreReadAt1536By1024()
    {
        string scene = Path.Combine(LookCatalogLoader.ShippedFolder, "tabletop", "scene", "scene-light.jpg");

        JpegHeader.TryRead(scene, out PixelSize size).Should().BeTrue();
        size.Should().Be(new PixelSize(1536, 1024));
    }

    [Theory]
    [InlineData(0xC0, 1024, 768)]
    [InlineData(0xC1, 33, 7)]
    [InlineData(0xC2, 1536, 1024)]
    public void AFrameHeader_GivesTheSize_AfterOtherSegmentsAndFillBytes(byte frame, int width, int height)
    {
        byte[] data =
        [
            .. _soi,
            .. Segment(0xE0, [0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]),
            0xFF, 0xFF,
            .. Segment(0xFE, "Baffleword art"u8.ToArray()),
            .. Segment(0xC4, new byte[20]),
            .. Segment(frame, [8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 3, 1, 0x11, 0, 2, 0x11, 1, 3, 0x11, 1]),
        ];

        JpegHeader.TryParse(data, out PixelSize size).Should().BeTrue();
        size.Should().Be(new PixelSize(width, height));
    }

    [Fact]
    public void ATruncatedHeader_OrAScanBeforeAnyFrame_IsNotAJpeg()
    {
        byte[] frame = [.. Segment(0xC0, [8, 0x04, 0x00, 0x06, 0x00, 3])];
        byte[] truncated = [.. _soi, .. frame[..6]];
        byte[] scanFirst = [.. _soi, .. Segment(0xDA, new byte[8]), .. frame];

        JpegHeader.TryParse(truncated, out _).Should().BeFalse();
        JpegHeader.TryParse(scanFirst, out _).Should().BeFalse();
    }

    [Fact]
    public void APngOrAZeroSizedFrame_IsNotAJpeg()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];
        byte[] empty = [.. _soi, .. Segment(0xC0, [8, 0, 0, 0x06, 0x00, 3, 1, 0x11, 0])];

        JpegHeader.TryParse(png, out _).Should().BeFalse();
        JpegHeader.TryParse(empty, out _).Should().BeFalse();
    }

    // A marker segment: the marker, its two-byte length (counting itself) and its payload.
    private static byte[] Segment(byte marker, byte[] payload) =>
        [0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2), .. payload];
}
