// <copyright file="UiScaleTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Controls;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Xunit;

/// <summary>
/// One UI scale for every screen, from the window height (Auto) or the player's size, between 1.0 and 4.0,
/// never laying a screen out smaller than 800 x 600.
/// </summary>
public sealed class UiScaleTests
{
    [Theory]
    [InlineData(800, 600, 1.0)]
    [InlineData(1280, 720, 1.0)]
    [InlineData(1280, 800, 1.0)]
    [InlineData(1920, 1080, 1.35)]
    [InlineData(2560, 1080, 1.35)]
    [InlineData(2560, 1440, 1.8)]
    [InlineData(2880, 1600, 2.0)]
    [InlineData(5120, 2880, 3.6)]
    [InlineData(3840, 2160, 2.7)]
    [InlineData(7680, 4320, 4.0)]
    public void Auto_IsTheWindowHeightOver800_Between1And4(double width, double height, double scale) =>
        UiScaleHost.ScaleFor(new Size(width, height), UiSize.Auto).Should().BeApproximately(scale, 1e-9);

    [Fact]
    public void Auto_InANarrowWindow_KeepsAtLeastAn800PixelWideLayout()
    {
        // 1.5 by height, but 1000 / 800 = 1.25 is all the width allows.
        UiScaleHost.ScaleFor(new Size(1000, 1200), UiSize.Auto).Should().BeApproximately(1.25, 1e-9);
    }

    [Theory]
    [InlineData(UiSize.Percent100, 1920, 1080, 1.0)]
    [InlineData(UiSize.Percent125, 1920, 1080, 1.25)]
    [InlineData(UiSize.Percent150, 1920, 1080, 1.5)]
    [InlineData(UiSize.Percent100, 3840, 2160, 1.0)]
    [InlineData(UiSize.Percent150, 1280, 800, 1.3333333333333333)]
    [InlineData(UiSize.Percent125, 800, 600, 1.0)]
    public void AChosenSize_IsKept_WhereTheWindowHasRoomForIt(UiSize size, double width, double height, double scale) =>
        UiScaleHost.ScaleFor(new Size(width, height), size).Should().BeApproximately(scale, 1e-9);

    [Theory]
    [InlineData(double.PositiveInfinity, 800)]
    [InlineData(0, 0)]
    [InlineData(0, 900)]
    public void AnUnmeasuredOrEmptyWindow_IsAtScaleOne(double width, double height) =>
        UiScaleHost.ScaleFor(new Size(width, height), UiSize.Auto).Should().Be(1.0);
}
