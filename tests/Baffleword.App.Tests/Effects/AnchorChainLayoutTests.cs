// <copyright file="AnchorChainLayoutTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Xunit;

/// <summary>
/// The Anchor's chain border laid along the board tray's border: its chains stay inside
/// the tray and between its edge and the tiles' block, at a scale that fits the narrowest side, each side filled from
/// corner to corner, and the anchor hangs beside the board, never below the tray.
/// </summary>
public sealed class AnchorChainLayoutTests
{
    [Theory]
    [InlineData(20, 360)]
    [InlineData(32, 440)]
    [InlineData(48, 640)]
    public void TheChains_StayInTheTray_AndClearOfTheTiles_AndTheAnchorBesideIt(double margin, double size)
    {
        var tray = new Rect(0, 0, size, size);
        var tiles = tray.Deflate(margin);

        AnchorChainFrame laid = AnchorChainLayout.Lay(tiles, tray);
        AnchorChainPiece anchor = laid.Pieces[^1];
        List<AnchorChainPiece> chains = [.. laid.Pieces.Take(laid.Pieces.Count - 1)];

        laid.Scale.Should().BeApproximately((margin - 2) / 78, 1e-9, "the chains fit the tray's border on its narrowest side, the rings' reach included");
        chains.Should().AllSatisfy(piece => tray.Inflate(0.01).Contains(piece.Destination).Should().BeTrue($"{piece} stays in the tray"));
        anchor.Destination.Left.Should().BeGreaterThan(tray.Right, "the anchor hangs beside the board");
        anchor.Destination.Bottom.Should().BeLessThanOrEqualTo(tray.Bottom, "and never below the tray, where the feedback line is");
    }

    [Fact]
    public void EachSide_IsFilledFromCornerToCorner_WithWholeLinks()
    {
        var tray = new Rect(10, 20, 440, 440);
        var tiles = tray.Deflate(32);

        AnchorChainFrame laid = AnchorChainLayout.Lay(tiles, tray);
        List<AnchorChainPiece> top = [.. laid.Pieces.Skip(4).Where(piece => piece.Source.Top < 100 && piece.Source.Left > 250 && piece.Source.Right < 400)];

        top.Should().NotBeEmpty();
        for (int i = 1; i < top.Count; i++)
        {
            top[i].Destination.Left.Should().BeLessThan(top[i - 1].Destination.Right, "each length reaches over the next, so no hairline shows");
        }

        double step = top.Count > 1 ? top[1].Destination.Left - top[0].Destination.Left : top[0].Destination.Width;
        (step / (79 * laid.Scale)).Should().BeInRange(0.75, 1.5, "a length is stretched or squeezed only a little, so whole links meet");
    }

    [Fact]
    public void ATrayWithNoBorderRoundItsTiles_GetsNoChains()
    {
        var tray = new Rect(0, 0, 300, 300);

        AnchorChainLayout.Lay(tray, tray).Should().BeSameAs(AnchorChainFrame.Empty);
    }
}
