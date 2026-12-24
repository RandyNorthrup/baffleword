// <copyright file="SceneTexturesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Scenes;
using SkiaSharp;
using Xunit;

/// <summary>
/// A scene's pictures: decoded the first time the scene is shown, with a soft copy for the depth of field, and freed
/// only when the look that owns them and every scene still drawing them have let go.
/// </summary>
public sealed class SceneTexturesTests
{
    [Fact]
    public void Decoding_PreparesThePainting_ASoftQuarterSizeCopy_AndTheDepthMap()
    {
        SceneTextures textures = SceneTextures.Decode(Png(240, 160, SKColors.SteelBlue), Png(120, 80, SKColors.White));
        try
        {
            textures.Scene.Width.Should().Be(240);
            textures.Soft.Width.Should().Be(240 / SceneTextures.SoftReduction);
            textures.Soft.Height.Should().Be(160 / SceneTextures.SoftReduction);
            textures.Depth!.Width.Should().Be(120);
            textures.References.Should().Be(1, "the caller holds the one reference");
        }
        finally
        {
            textures.Release();
        }

        textures.IsFreed.Should().BeTrue();
    }

    [Fact]
    public void BytesThatAreNotAPicture_DoNotDecode()
    {
        Action scene = () => SceneTextures.Decode("not a picture"u8.ToArray(), null);
        Action depth = () => SceneTextures.Decode(Png(16, 16, SKColors.Red), [1, 2, 3]);

        scene.Should().Throw<InvalidDataException>();
        depth.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void AScene_IsDecodedOnce_TheFirstTimeItIsShown()
    {
        int decodes = 0;
        using var asset = new SceneAsset("test/light", Decode, SceneLayout.Default, SKColors.Transparent, null);
        asset.IsDecoded.Should().BeFalse("nothing is decoded until a screen shows the scene");

        using (asset.Acquire())
        using (asset.Acquire())
        {
            decodes.Should().Be(1);
            asset.IsDecoded.Should().BeTrue();
        }

        decodes.Should().Be(1);

        SceneTextures Decode()
        {
            decodes++;
            return SceneTextures.Decode(Png(64, 64, SKColors.Tan), null);
        }
    }

    [Fact]
    public void ThePictures_OutliveTheirLook_UntilTheLastSceneDrawingThemLetsGo()
    {
        var asset = new SceneAsset("test/dark", () => SceneTextures.Decode(Png(64, 64, SKColors.Navy), Png(32, 32, SKColors.Gray)), SceneLayout.Default, SKColors.Transparent, null);
        SceneTextureLease drawing = asset.Acquire();
        SceneTextures textures = asset.DecodedTextures!;
        textures.References.Should().Be(2, "the look and one scene");

        asset.Dispose();
        textures.IsFreed.Should().BeFalse("a scene still draws them");
        drawing.Textures.Should().BeSameAs(textures);

        drawing.Dispose();
        textures.IsFreed.Should().BeTrue();
        Action reuse = () => _ = drawing.Textures;
        reuse.Should().Throw<ObjectDisposedException>();
        Action late = () => asset.Acquire();
        late.Should().Throw<ObjectDisposedException>("a swapped-out look is never drawn again");
    }

    [Fact]
    public void ALookSwappedOutBeforeItsSceneWasShown_FreesNothingBecauseNothingWasDecoded()
    {
        int decodes = 0;
        var asset = new SceneAsset("test/never", Decode, SceneLayout.Default, SKColors.Transparent, null);

        asset.Dispose();

        decodes.Should().Be(0);
        asset.IsDisposed.Should().BeTrue();

        SceneTextures Decode()
        {
            decodes++;
            return SceneTextures.Decode(Png(8, 8, SKColors.Red), null);
        }
    }

    internal static byte[] Png(int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(color);
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
