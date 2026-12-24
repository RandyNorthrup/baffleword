// <copyright file="ArcadeBoardRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The living board on screen. A word's cascade plays on the host's clock: the new tiles start above the
/// board and drop into place, the tiles above fall, and everything comes to rest; captures show it frame by frame in
/// both themes. Gold tiles show the gold shimmer under their letter and wildcards their swirl; under reduced motion the
/// cascade crossfades and nothing travels. A tile popping at the board's edge swells past it uncut, while the tiles'
/// clip stays inside the inner tray.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ArcadeBoardRenderTests
{
    private static readonly int[] _captureSteps = [0, 6, 15, 27, 45];

    [Fact(Timeout = 120_000)]
    public async Task ACascade_DropsTheNewTilesIn_OnTheHostsClock_AndComesToRest_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var clock = new SteppedClock();
                    var stage = new ArcadeStage();
                    ArcadeGameView view = stage.Game();
                    var game = (ArcadeGameViewModel)view.DataContext!;
                    FxLayer.SetTimeProvider(view, clock);
                    Window window = RenderHost.Show(view, theme, 1280, 800);
                    string name = RenderHost.Name(theme);
                    try
                    {
                        HashSet<int> before = [.. game.Tiles.Select(tile => tile.Id)];
                        stage.TraceFreshWord(game);
                        RenderHost.Pump(1);
                        ArcadeTileViewModel[] dropped = [.. game.Tiles.Where(tile => !before.Contains(tile.Id))];
                        if (dropped.Length == 0)
                        {
                            problems.Add($"{name}: no tile dropped in");
                            continue;
                        }

                        double start = Offset(view, dropped[0]);
                        if (start >= 0)
                        {
                            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: a new tile starts at {start:F1}, not above its square"));
                        }

                        int step = 0;
                        foreach (int target in _captureSteps)
                        {
                            for (; step < target; step++)
                            {
                                clock.Advance(GameFxScene.SteppedFrame);
                                RenderFrame(window);
                            }

                            RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"arcade/cascade/{name}-{step * 1000 / 60:000}ms.png"));
                        }

                        if (view.Animator.IsPlaying || dropped.Any(tile => Math.Abs(Offset(view, tile)) > 0.01))
                        {
                            problems.Add($"{name}: the board had not come to rest three quarters of a second after the word");
                        }
                    }
                    finally
                    {
                        window.Close();
                        game.Dispose();
                        RenderHost.Pump(1);
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task GoldAndWildcardTiles_ShowTheirSheets_UnderTheLetters()
    {
        (int gold, int wildcard, bool goldDrawn, bool wildcardDrawn) = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage();
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(6);
                    List<SpriteSheetPlayer> players = RenderHost.FindAll<SpriteSheetPlayer>(window, player => player.IsEffectivelyVisible);
                    bool Drawn(string sheet) => players.Any(player => player.Sheet?.Manifest.Name == sheet && player.Diagnostics.HoldsSheet);
                    RenderHost.SaveCapture(window, "arcade/skins-gold-and-wildcard.png");
                    return (game.Tiles.Count(tile => tile.IsGold), game.Tiles.Count(tile => tile.IsWildcard), Drawn(FxSpriteNames.GoldShimmer), Drawn(FxSpriteNames.WildcardSwirl));
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        (gold, wildcard).Should().Be((1, 1), "the staged level spawns one of each");
        goldDrawn.Should().BeTrue("a Gold tile wears the gold shimmer");
        wildcardDrawn.Should().BeTrue("a wildcard wears its swirl");
    }

    [Fact(Timeout = 60_000)]
    public async Task UnderReducedMotion_TheCascadeCrossfades_AndNothingTravels()
    {
        (double offset, double opacityThen, double opacityAfter) = await RenderHost.Session.Dispatch(
            () =>
            {
                var clock = new SteppedClock();
                var stage = new ArcadeStage();
                stage.Effects.SetReducedMotion(true);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    HashSet<int> before = [.. game.Tiles.Select(tile => tile.Id)];
                    stage.TraceFreshWord(game);
                    RenderHost.Pump(1);
                    ArcadeTileViewModel dropped = game.Tiles.First(tile => !before.Contains(tile.Id));
                    clock.Advance(TimeSpan.FromMilliseconds(90));
                    RenderFrame(window);
                    (double Offset, double Opacity) halfway = (Offset(view, dropped), Face(view, dropped)!.Opacity);
                    clock.Advance(TimeSpan.FromMilliseconds(200));
                    RenderFrame(window);
                    RenderHost.SaveCapture(window, "arcade/cascade/reduced-motion-after.png");
                    return (halfway.Offset, halfway.Opacity, Face(view, dropped)!.Opacity);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        offset.Should().Be(0, "under reduced motion a new tile never travels");
        opacityThen.Should().BeInRange(0.2, 0.8, "it fades in where it rests");
        opacityAfter.Should().Be(1);
    }

    [Fact(Timeout = 60_000)]
    public async Task ACornerTileAtFullSwell_IsNotCutAtTheBoardsEdge_AndTheClipStaysInTheInnerTray()
    {
        (int still, int left, int top, bool sameClip, bool inTray) = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage();
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                FxLayer.SetTimeProvider(view, new SteppedClock());
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    ItemsControl faces = RenderHost.Find<ItemsControl>(view, items => items.Name == "BoardGrid");
                    ItemsControl letters = RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid");
                    Control tray = RenderHost.Find<Control>(view, control => control.Name == "BoardInnerTray");
                    ArcadeTileViewModel corner = game.Tiles.Single(tile => tile.Row == 0 && tile.Column == 0);
                    RawFrame rest = RawFrame.Capture(window);
                    RawFrame restAgain = RawFrame.Capture(window);

                    Swell(faces, corner);
                    Swell(letters, corner);
                    RawFrame swollen = RawFrame.Capture(window);
                    RenderHost.SaveCapture(window, "arcade/cascade/corner-tile-full-swell.png");

                    // Strips just outside the board's left and top edges beside the corner tile, as far as its swell reaches.
                    // The board is drawn at its board scale: the tile and its swell are measured on screen.
                    Matrix shown = faces.TransformToVisual(window)!.Value;
                    Point origin = default(Point).Transform(shown);
                    double tile = game.TileSize * shown.M11;
                    double reach = tile * (ArcadeTileMotion.SwellScale - 1) / 2;
                    var leftStrip = new Rect(origin.X - reach + 1, origin.Y + 12, reach - 2, tile - 24);
                    var topStrip = new Rect(origin.X + 12, origin.Y - reach + 1, tile - 24, reach - 2);
                    Rect clip = faces.Clip?.Bounds ?? faces.Bounds.WithX(0).WithY(0);
                    Rect clipInTray = clip.TransformToAABB(faces.TransformToVisual(tray)!.Value);
                    return (
                        restAgain.ChangedPixels(rest, leftStrip) + restAgain.ChangedPixels(rest, topStrip),
                        swollen.ChangedPixels(rest, leftStrip),
                        swollen.ChangedPixels(rest, topStrip),
                        letters.Clip?.Bounds == faces.Clip?.Bounds,
                        new Rect(tray.Bounds.Size).Inflate(0.5).Contains(clipInTray));
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        still.Should().Be(0, "nothing else moves at the board's edge");
        left.Should().BePositive("the swollen corner tile draws past the board's left edge");
        top.Should().BePositive("and past its top edge");
        sameClip.Should().BeTrue("the letters are clipped as the faces are");
        inTray.Should().BeTrue("the clip never reaches past the inner tray, which hides the tiles dropping in");
    }

    // Poses a tile as a pop's swell peaks: its face and letter both scaled by the swell.
    private static void Swell(ItemsControl layer, ArcadeTileViewModel tile)
    {
        Control panel = ((ContentPresenter)layer.ContainerFromItem(tile)!).Child!;
        ScaleTransform scale = ((TransformGroup)panel.RenderTransform!).Children.OfType<ScaleTransform>().Single();
        scale.ScaleX = ArcadeTileMotion.SwellScale;
        scale.ScaleY = ArcadeTileMotion.SwellScale;
    }

    // Renders one animation frame at the clock's time: the board's animator poses its tiles in that frame.
    private static void RenderFrame(Window window)
    {
        bool animated = false;
        window.RequestAnimationFrame(_ => animated = true);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        Dispatcher.UIThread.RunJobs();
        while (!animated && waited.Elapsed < TimeSpan.FromSeconds(10))
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static Control? Face(ArcadeGameView view, ArcadeTileViewModel tile) =>
        (RenderHost.Find<ItemsControl>(view, items => items.Name == "BoardGrid").ContainerFromItem(tile) as ContentPresenter)?.Child;

    private static double Offset(ArcadeGameView view, ArcadeTileViewModel tile) =>
        Face(view, tile)?.RenderTransform is TransformGroup group ? group.Children.OfType<TranslateTransform>().Single().Y : double.NaN;
}
