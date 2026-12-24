// <copyright file="WebPDecodeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The format: the game decodes WebP the same on every OS it ships on. CI runs these on Linux and
/// Windows with every push, and on macOS in the sprite-decode workflow (.github/workflows/sprite-decode.yml). The
/// fixture is a 13 × 9 pattern of every kind of alpha with its PNG twin; every shipped page decodes at the size its sheet's
/// atlas gives.
/// </summary>
[Trait("Category", "SpriteDecode")]
public sealed class WebPDecodeTests
{
    private static readonly string _fixtures = Path.Combine(AppContext.BaseDirectory, "TestData", "WebP");

    [Fact]
    public void LosslessWebP_DecodesToExactlyThePixelsOfItsPngTwin()
    {
        using SKBitmap webp = Decode(Path.Combine(_fixtures, "pattern.webp"));
        using SKBitmap png = Decode(Path.Combine(_fixtures, "pattern.png"));

        (webp.Width, webp.Height).Should().Be((13, 9));
        Pixels(webp).Should().Equal(Pixels(png), "lossless WebP keeps every channel of every pixel");
        webp.GetPixel(0, 0).Should().Be(SKColors.White);
        webp.GetPixel(12, 8).Alpha.Should().Be(0);
    }

    [Fact]
    public void EveryShippedWebPPage_Decodes_AtTheSizeItsAtlasGives()
    {
        int pages = 0;
        foreach (string manifestPath in Directory.EnumerateFiles(ShippedSprites.SheetsFolder, "*.json", SearchOption.AllDirectories))
        {
            SpriteSheetManifest manifest = SpriteSheetManifest.Parse(File.ReadAllText(manifestPath));
            if (manifest.Atlas is not { } atlas)
            {
                continue;
            }

            foreach (SpriteAtlasPage page in atlas.Pages)
            {
                using SKBitmap bitmap = Decode(Path.Combine(Path.GetDirectoryName(manifestPath)!, page.File));
                (bitmap.Width, bitmap.Height).Should().Be((page.Width, page.Height), page.File);
                pages++;
            }
        }

        pages.Should().BeGreaterThan(0, "the larger sheets ship as WebP pages");
    }

    private static SKBitmap Decode(string path)
    {
        using var codec = SKCodec.Create(path);
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var bitmap = new SKBitmap(info);
        codec.GetPixels(info, bitmap.GetPixels()).Should().Be(SKCodecResult.Success, path);
        return bitmap;
    }

    private static byte[] Pixels(SKBitmap bitmap) => bitmap.Bytes;
}
