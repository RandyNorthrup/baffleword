// <copyright file="TutorialRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Xunit;

/// <summary>
/// The tracing tutorial is traced with the pointer as the game's board is: pressing the lit C, dragging
/// through the A to the T and letting go plays CAT and moves the coach mark on to Rotate, whose button turns to the
/// primary look.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TutorialRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task DraggingThroughTheLitWord_PlaysIt_AndTheCoachMarkMovesOnToRotate()
    {
        (TutorialStep Step, string Coach, bool RotateIsPrimary, int LitBefore) result = await RenderHost.Session.Dispatch(
            () =>
            {
                TutorialViewModel tutorial = Screens.Tutorial(TutorialStep.Trace);
                var view = new TutorialView { DataContext = tutorial };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump();
                    List<NineSliceFrame> tiles = [.. view.GetVisualDescendants().OfType<NineSliceFrame>().Where(f => f.Classes.Contains("tile"))];
                    int lit = tiles.Count(t => t.Classes.Contains("lit"));
                    Point Centre(int index) => new Rect(tiles[index].Bounds.Size).TransformToAABB(tiles[index].TransformToVisual(window)!.Value).Center;

                    window.MouseDown(Centre(0), MouseButton.Left);
                    window.MouseMove(Centre(1), RawInputModifiers.LeftMouseButton);
                    window.MouseMove(Centre(2), RawInputModifiers.LeftMouseButton);
                    window.MouseUp(Centre(2), MouseButton.Left);
                    RenderHost.Pump(2);
                    RenderHost.SaveCapture(window, "tutorial/light-after-cat-1280x800.png");
                    Button rotate = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RotateButton");
                    return (tutorial.Step, tutorial.CoachText, rotate.Classes.Contains("primary"), lit);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.LitBefore.Should().Be(3, "the coach mark lights C, A and T");
        result.Step.Should().Be(TutorialStep.Rotate);
        result.Coach.Should().EndWith("Press Rotate.");
        result.RotateIsPrimary.Should().BeTrue("the button the coach mark points at turns to the primary look");
    }

    [Theory(Timeout = 60_000)]
    [InlineData(TutorialStep.Trace)]
    [InlineData(TutorialStep.Rotate)]
    [InlineData(TutorialStep.Pause)]
    [InlineData(TutorialStep.Done)]
    public async Task InTheSmallestWindow_TheBoardShrinksWhole_SoItsTilesStaySquareAndApart(TutorialStep step)
    {
        List<Rect> tiles = await RenderHost.Session.Dispatch(
            () =>
            {
                var view = new TutorialView { DataContext = Screens.Tutorial(step) };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    RenderHost.Pump();
                    return view.GetVisualDescendants().OfType<NineSliceFrame>()
                        .Where(frame => frame.Classes.Contains("tile"))
                        .Select(tile => new Rect(tile.Bounds.Size).TransformToAABB(tile.TransformToVisual(window)!.Value))
                        .ToList();
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        tiles.Should().HaveCount(9);
        tiles.Should().OnlyContain(tile => Math.Abs(tile.Width - tile.Height) < 1, "a tile is square");
        for (int row = 0; row < 2; row++)
        {
            (tiles[(row + 1) * 3].Top - tiles[row * 3].Bottom).Should().BeGreaterThan(4, "the rows stay apart");
        }
    }
}
