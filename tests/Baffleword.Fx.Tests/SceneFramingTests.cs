// <copyright file="SceneFramingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Scenes;
using Xunit;

/// <summary>
/// Cover-cropping a 3:2 scene master: it fills 16:9, 16:10 and 4:3 screens edge to edge, cutting only the top and
/// bottom or only the sides, centered on the safe area, which always stays in view at those aspects.
/// </summary>
public sealed class SceneFramingTests
{
    private const float MasterWidth = 1536;
    private const float MasterHeight = 1024;

    [Theory]
    [InlineData(1920, 1080, 0, 80, SceneCropAxis.TopAndBottom)]
    [InlineData(1280, 720, 0, 80, SceneCropAxis.TopAndBottom)]
    [InlineData(1280, 800, 0, 32, SceneCropAxis.TopAndBottom)]
    [InlineData(1024, 768, 85.33, 0, SceneCropAxis.Sides)]
    [InlineData(800, 600, 85.33, 0, SceneCropAxis.Sides)]
    [InlineData(1536, 1024, 0, 0, SceneCropAxis.None)]
    [InlineData(768, 512, 0, 0, SceneCropAxis.None)]
    public void A3To2Master_CoversEachScreen_CroppingOneAxisAroundTheSafeArea(float width, float height, float side, float topAndBottom, SceneCropAxis axis)
    {
        SceneCrop crop = SceneFraming.Cover(MasterWidth, MasterHeight, SceneLayout.Default.SafeArea, width, height);

        crop.Axis.Should().Be(axis);
        crop.Source.X.Should().BeApproximately(side, 0.5f);
        crop.Source.Y.Should().BeApproximately(topAndBottom, 0.5f);
        crop.Source.Width.Should().BeApproximately(MasterWidth - (2 * side), 1f);
        crop.Source.Height.Should().BeApproximately(MasterHeight - (2 * topAndBottom), 1f);
        crop.SafeAreaVisible.Should().BeTrue();

        // The crop fills the screen exactly, with no letterbox: the picture is scaled to the screen's longer fit.
        (crop.Source.Width * crop.Scale).Should().BeApproximately(width, 0.5f);
        (crop.Source.Height * crop.Scale).Should().BeApproximately(height, 0.5f);
    }

    [Fact]
    public void AScreenWiderThanTheSupportedAspects_SaysTheSafeAreaIsCut()
    {
        // 21:9 cuts 188 px from the top and bottom, past the safe area's 88 px of room.
        SceneCrop crop = SceneFraming.Cover(MasterWidth, MasterHeight, SceneLayout.Default.SafeArea, 2560, 1080);

        crop.Axis.Should().Be(SceneCropAxis.TopAndBottom);
        crop.SafeAreaVisible.Should().BeFalse();
    }

    [Fact]
    public void TheCrop_FollowsAnOffCentreSafeArea_WithoutLeavingThePicture()
    {
        // The safe area hugs the bottom of the master: the 16:9 crop slides down to keep it, but stops at the edge.
        var low = new FxRect(0.1f, 0.6f, 0.8f, 0.4f);

        SceneCrop crop = SceneFraming.Cover(MasterWidth, MasterHeight, low, 1920, 1080);

        crop.Source.Bottom.Should().BeApproximately(MasterHeight, 0.01f);
        crop.SafeAreaVisible.Should().BeTrue();
    }

    [Fact]
    public void ACrop_MapsOntoTheSmallerCopiesOfThePicture()
    {
        SceneCrop crop = SceneFraming.Cover(MasterWidth, MasterHeight, SceneLayout.Default.SafeArea, 1920, 1080);

        FxRect depth = SceneFraming.MapTo(crop, MasterWidth, MasterHeight, 768, 512);

        depth.Should().Be(new FxRect(crop.Source.X / 2, crop.Source.Y / 2, crop.Source.Width / 2, crop.Source.Height / 2));
    }

    [Theory]
    [InlineData(0, 1024, 800, 600)]
    [InlineData(1536, -1, 800, 600)]
    [InlineData(1536, 1024, float.NaN, 600)]
    [InlineData(1536, 1024, 800, 0)]
    public void Cover_RejectsSizesThatAreNotPositive(float imageWidth, float imageHeight, float screenWidth, float screenHeight)
    {
        Action act = () => SceneFraming.Cover(imageWidth, imageHeight, SceneLayout.Default.SafeArea, screenWidth, screenHeight);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
