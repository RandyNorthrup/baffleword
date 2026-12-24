// <copyright file="WindowPlacementTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Services;
using Xunit;

/// <summary>
/// The windowed game opens where the player left it, kept on a connected screen, or at 80% of the primary
/// work area the first time.
/// </summary>
public sealed class WindowPlacementTests
{
    private static readonly Size _minimum = new(800, 600);

    // A 1920 x 1080 primary at 100% (taskbar 40 px) and a 2560 x 1440 screen at 150% to its left.
    private static readonly ScreenArea _primary = new(new PixelRect(0, 0, 1920, 1040), 1.0, IsPrimary: true);
    private static readonly ScreenArea _left = new(new PixelRect(-2560, 0, 2560, 1400), 1.5, IsPrimary: false);

    [Fact]
    public void NothingStored_OpensAt80PercentOfThePrimaryWorkArea_Centred()
    {
        WindowBounds placed = WindowPlacement.Place(null, [_left, _primary], _minimum);

        placed.Width.Should().Be(1536);
        placed.Height.Should().Be(832);
        placed.X.Should().Be((1920 - 1536) / 2);
        placed.Y.Should().Be((1040 - 832) / 2);
    }

    [Fact]
    public void NothingStored_OnAHighDpiScreen_SizesInDeviceIndependentPixels()
    {
        var deck = new ScreenArea(new PixelRect(0, 0, 2560, 1600), 2.0, IsPrimary: true);

        WindowBounds placed = WindowPlacement.Place(null, [deck], _minimum);

        placed.Width.Should().Be(1024, "80% of 1280 device-independent pixels");
        placed.Height.Should().Be(640);
        placed.X.Should().Be((2560 - 2048) / 2);
    }

    [Fact]
    public void StoredBoundsOnAConnectedScreen_AreKept()
    {
        var stored = new WindowBounds(-2000, 100, 1100, 700);

        WindowPlacement.Place(stored, [_left, _primary], _minimum).Should().Be(stored);
    }

    [Fact]
    public void StoredBoundsOnAScreenNoLongerConnected_MoveToThePrimary_AtTheirSize()
    {
        var stored = new WindowBounds(-2000, 100, 1100, 700);

        WindowBounds placed = WindowPlacement.Place(stored, [_primary], _minimum);

        placed.Width.Should().Be(1100);
        placed.Height.Should().Be(700);
        placed.X.Should().Be((1920 - 1100) / 2);
        placed.Y.Should().Be((1040 - 700) / 2);
    }

    [Fact]
    public void AWindowWhoseTitleBarIsOffScreen_IsBroughtBackOn()
    {
        // Only a sliver of the top edge would show at the bottom-right corner: not enough to grab.
        var stored = new WindowBounds(1900, 1030, 900, 700);

        WindowBounds placed = WindowPlacement.Place(stored, [_primary], _minimum);

        placed.X.Should().BeInRange(0, 1920 - 900);
        placed.Y.Should().BeInRange(0, 1040 - 700);
    }

    [Fact]
    public void AWindowPartlyOffItsScreen_IsMovedInside()
    {
        var stored = new WindowBounds(1500, 600, 900, 700);

        WindowBounds placed = WindowPlacement.Place(stored, [_primary], _minimum);

        placed.Should().Be(new WindowBounds(1920 - 900, 1040 - 700, 900, 700));
    }

    [Fact]
    public void AWindowLargerThanItsScreen_IsClampedToTheWorkArea_AndNeverBelowTheMinimum()
    {
        WindowBounds large = WindowPlacement.Place(new WindowBounds(10, 10, 3000, 2000), [_primary], _minimum);
        WindowBounds small = WindowPlacement.Place(new WindowBounds(10, 10, 300, 200), [_primary], _minimum);

        large.Should().Be(new WindowBounds(0, 0, 1920, 1040));
        small.Width.Should().Be(800);
        small.Height.Should().Be(600);
    }

    [Fact]
    public void NoScreens_KeepsTheStoredBounds_OrTheMinimum()
    {
        var stored = new WindowBounds(5, 6, 1000, 700);

        WindowPlacement.Place(stored, [], _minimum).Should().Be(stored);
        WindowPlacement.Place(null, [], _minimum).Should().Be(new WindowBounds(0, 0, 800, 600));
    }

    [Theory]
    [InlineData("12,-30,1024,768.5", true)]
    [InlineData("12,-30,1024", false)]
    [InlineData("12,x,1024,768", false)]
    [InlineData("12,30,0,768", false)]
    [InlineData("12,30,NaN,768", false)]
    [InlineData(null, false)]
    public void TheStoredForm_RoundTrips_AndRefusesAnythingElse(string? value, bool usable)
    {
        WindowBounds.TryParse(value, out WindowBounds parsed).Should().Be(usable);
        if (usable)
        {
            parsed.Format().Should().Be(value);
        }
    }
}
