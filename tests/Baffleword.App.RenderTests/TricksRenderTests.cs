// <copyright file="TricksRenderTests.cs" company="Randy Northrup">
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
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Fx.Avalonia;
using SkiaSharp;
using Xunit;

/// <summary>
/// On screen: a Hammer's targeting prompt, over a board with ice lit to pick, passes the readability gates (its
/// text and the HUD's against the look, everything inside the window) in the M7 worlds' looks, in both themes, at
/// 800 x 600, 1280 x 800, 1920 x 1080 and 3840 x 2160. On screen: while the Anchor holds, its chains run along
/// the board tray's border and cover no tile and no text (the letters, the HUD, the rails' titles, the feedback line and a
/// targeting prompt) in the M7 worlds' looks, both themes, at 800 x 600, 1280 x 800 and 1920 x 1080; their drop never
/// covers the clock and ends where they hold.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TricksRenderTests
{
    // How far round the chains' border its pieces may reach (the anchor beside the tray), in pixels.
    private const int AloneMargin = 200;

    private static readonly string[] _looks = ["verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast"];
    private static readonly string[] _themes = ["light", "dark"];

    public static TheoryData<string, string, int, int> AtTheSmallSizes => Cases((800, 600), (1280, 800));

    public static TheoryData<string, string, int, int> AtFullHd => Cases((1920, 1080));

    public static TheoryData<string, string, int, int> AtFourK => Cases((3840, 2160));

    public static TheoryData<string, string, int, int> AnchoredAtTheSmallSizes => Cases((800, 600), (1280, 800));

    public static TheoryData<string, string, int, int> AnchoredAtFullHd => Cases((1920, 1080));

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(AtTheSmallSizes))]
    public Task TheTargetingPrompt_PassesTheReadabilityGates_AtTheSmallSizes(string lookId, string themeName, int width, int height) =>
        JudgePromptAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(AtFullHd))]
    public Task TheTargetingPrompt_PassesTheReadabilityGates_AtFullHd(string lookId, string themeName, int width, int height) =>
        JudgePromptAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 900_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(AtFourK))]
    public Task TheTargetingPrompt_PassesTheReadabilityGates_AtFourK(string lookId, string themeName, int width, int height) =>
        JudgePromptAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(AnchoredAtTheSmallSizes))]
    public Task WhileTheAnchorHolds_ItsChainsCoverNoLetterAndNoText_AtTheSmallSizes(string lookId, string themeName, int width, int height) =>
        JudgeAnchorAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(AnchoredAtFullHd))]
    public Task WhileTheAnchorHolds_ItsChainsCoverNoLetterAndNoText_AtFullHd(string lookId, string themeName, int width, int height) =>
        JudgeAnchorAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheAnchorsChains_DropIntoTheirHold_NeverOverTheClock_AndUnderReducedMotionHoldAtOnce(bool reducedMotion)
    {
        // The chains fade in as they drop between the rails and end along the tray. Reduced motion holds at once.
        (bool ShownAtOnce, double FirstScale, double FirstOpacity, bool StaysBetweenRails, bool EndsAtRest, double TrayLeft, double ChainsLeft, double Scale) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: [new("anchor", 1)], catalog: ArcadeStage.WithSpawns("[]"));
                stage.EconomyStore.State = stage.EconomyStore.State! with { Loadout = ["anchor", null, null] };
                stage.Effects.SetReducedMotion(reducedMotion);
                stage.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(reducedMotion);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    var chains = RenderHost.Find<Baffleword.App.Controls.AnchorChainBorder>(view, border => border.Name == "AnchorHold");
                    var hud = RenderHost.Find<Control>(view, control => control.Name == "Hud");
                    var wallet = RenderHost.Find<Control>(view, control => control.Name == "WalletFrame");
                    var tray = RenderHost.Find<Control>(view, control => control.Name == "BoardTray");
                    double left = hud.TranslatePoint(new Point(hud.Bounds.Width, 0), window)!.Value.X;
                    double right = wallet.TranslatePoint(default, window)!.Value.X;
                    game.Slots[0].UseCommand.Execute(null);
                    RenderHost.Pump(2);
                    bool shown = chains.IsEffectivelyVisible;
                    double firstScale = (chains.RenderTransform as TransformGroup)?.Children.OfType<ScaleTransform>().FirstOrDefault()?.ScaleX ?? 1;
                    double firstOpacity = chains.Opacity;
                    bool betweenRails = true;
                    for (int frame = 0; frame < 90; frame++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
                        RenderFrame(window);
                        Rect drawn = new Rect(chains.Bounds.Size).TransformToAABB(chains.TransformToVisual(window)!.Value);
                        betweenRails &= drawn.Left >= left && drawn.Right <= right;
                    }

                    RawFrame.Last(window).SavePng(string.Create(CultureInfo.InvariantCulture, $"arcade/tricks/anchor-holding-{(reducedMotion ? "reduced" : "full")}.png"));
                    bool atRest = chains.RenderTransform is null && chains.Opacity >= 1;
                    return (shown, firstScale, firstOpacity, betweenRails, atRest, tray.TranslatePoint(default, window)!.Value.X,
                        chains.TranslatePoint(default, window)!.Value.X, chains.Layout?.Scale ?? 0);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        seen.ShownAtOnce.Should().BeTrue("the chains show as the Anchor is used");
        seen.Scale.Should().BeGreaterThan(0, "the chains are laid along the tray");
        seen.ChainsLeft.Should().BeApproximately(seen.TrayLeft, 0.5, "the chains cover the tray's outer frame");
        seen.StaysBetweenRails.Should().BeTrue("the drop never covers the HUD or consumables");
        seen.EndsAtRest.Should().BeTrue("the drop ends where the chains hold");
        if (reducedMotion)
        {
            (seen.FirstScale, seen.FirstOpacity).Should().Be((1.0, 1.0), "under reduced motion the chains hold at once, with no drop");
        }
        else
        {
            seen.FirstOpacity.Should().BeLessThan(1, "the chains fade in as they drop");
        }
    }

    // Holds the Anchor (its drop played out), opens a Wild's targeting prompt under the board, and compares the screen
    // with the chains shown and hidden: no pixel of a tile, and none of any text outside the board, may change.
    private static async Task JudgeAnchorAsync(string lookId, string themeName, int width, int height, CancellationToken cancellationToken)
    {
        (List<string> problems, List<string> report) = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                List<string> lines = [];
                HeadlessTestApp.Looks.ShowLook(lookId);
                var stage = new ArcadeStage(bank: [new("anchor", 1), new("wild", 1)], catalog: ArcadeStage.WithSpawns("[]"));
                stage.EconomyStore.State = stage.EconomyStore.State! with { Loadout = ["anchor", "wild", null] };
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                Window window = RenderHost.Show(view, theme, width, height);
                string label = string.Create(CultureInfo.InvariantCulture, $"{lookId} {themeName} {width} x {height}");
                try
                {
                    RenderHost.Pump(4);
                    game.Slots[0].UseCommand.Execute(null);
                    stage.PlayFor(game, TimeSpan.FromSeconds(1.5));
                    for (int i = 0; i < 75; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
                        RenderFrame(window);
                    }

                    game.Slots[1].UseCommand.Execute(null);
                    RenderHost.Pump(4);
                    var chains = RenderHost.Find<Control>(view, control => control.Name == "AnchorHold");
                    if (!chains.IsEffectivelyVisible || !game.Targeting.IsActive || view.AnchorDrop.IsPlaying)
                    {
                        found.Add($"{label}: the chains (their drop over) or the Wild's prompt aren't showing");
                    }

                    // A pixel the chains hide is one they draw on (their own drawing, alone) whose color changes when they
                    // show: the screen is captured with them hidden, then shown again, and only their own pixels count, so
                    // a redraw that differs elsewhere (an antialiased ring's corner) is never taken for them.
                    chains.IsVisible = false;
                    RenderHost.Pump(2);
                    using SKBitmap bare = Snapshot(window);
                    chains.IsVisible = true;
                    RenderHost.Pump(2);
                    using SKBitmap shown = Snapshot(window);
                    RenderHost.SaveCapture(window, $"arcade/tricks/anchor/{lookId}-{themeName}-{width}x{height}.png");
                    using SKBitmap drawn = Alone((Baffleword.App.Controls.AnchorChainBorder)chains);
                    Matrix toChains = chains.TransformToVisual(window)!.Value.Invert();
                    int Covered(Rect box) => Changed(bare, shown, box, drawn, toChains);
                    var letters = RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid");
                    foreach (ArcadeTileViewModel tile in game.Tiles.Where(tile => !tile.IsBursting))
                    {
                        Control slot = ((ContentPresenter)letters.ContainerFromItem(tile)!).Child!;
                        Rect box = new Rect(slot.Bounds.Size).TransformToAABB(slot.TransformToVisual(window)!.Value).Deflate(1);
                        int covered = Covered(box);
                        lines.Add(string.Create(CultureInfo.InvariantCulture, $"tile {tile.Letter} at row {tile.Row + 1}, column {tile.Column + 1}: {covered} pixels changed"));
                        if (covered > 0)
                        {
                            found.Add(string.Create(CultureInfo.InvariantCulture, $"{label}: the chains cover the tile {tile.Letter} at row {tile.Row + 1}, column {tile.Column + 1} ({covered} pixels)"));
                        }
                    }

                    var board = RenderHost.Find<Control>(view, control => control.Name == "BoardGrid");
                    foreach (TextBlock text in RenderHost.FindAll<TextBlock>(view, text => text.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(text.Text) && !board.IsVisualAncestorOf(text)))
                    {
                        Rect box = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(window)!.Value).Intersect(new Rect(0, 0, width, height));
                        int covered = box.Width > 0 && box.Height > 0 ? Covered(box) : 0;
                        lines.Add(string.Create(CultureInfo.InvariantCulture, $"text \"{text.Text}\": {covered} pixels changed"));
                        if (covered > 0)
                        {
                            found.Add(string.Create(CultureInfo.InvariantCulture, $"{label}: the chains cover the text \"{text.Text}\" ({covered} pixels)"));
                        }
                    }

                    return (found, lines);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            cancellationToken);

        await File.WriteAllLinesAsync(
            Path.Combine(Directory.CreateDirectory(Path.Combine(RenderHost.CaptureDirectory, "arcade", "tricks", "anchor")).FullName, $"{lookId}-{themeName}-{width}x{height}.txt"),
            report,
            cancellationToken);
        problems.Should().BeEmpty();
    }

    // The pixels in an area that change when the chains show and that the chains draw on themselves (the window's pixel
    // taken back into the chains' own units, which the board scaler draws at the board's scale).
    private static int Changed(SKBitmap a, SKBitmap b, Rect area, SKBitmap drawn, Matrix toChains)
    {
        int changed = 0;
        for (int y = Math.Max(0, (int)area.Top); y < Math.Min(a.Height, (int)Math.Ceiling(area.Bottom)); y++)
        {
            for (int x = Math.Max(0, (int)area.Left); x < Math.Min(a.Width, (int)Math.Ceiling(area.Right)); x++)
            {
                Point local = new Point(x + 0.5, y + 0.5).Transform(toChains);
                int u = (int)Math.Floor(local.X) + AloneMargin;
                int v = (int)Math.Floor(local.Y) + AloneMargin;
                bool theirs = u >= 0 && v >= 0 && u < drawn.Width && v < drawn.Height && drawn.GetPixel(u, v).Alpha > 0;
                SKColor p = a.GetPixel(x, y);
                SKColor q = b.GetPixel(x, y);
                if (theirs && Math.Max(Math.Abs(p.Red - q.Red), Math.Max(Math.Abs(p.Green - q.Green), Math.Abs(p.Blue - q.Blue))) > 30)
                {
                    changed++;
                }
            }
        }

        return changed;
    }

    // The chains drawn alone, as their border draws its pieces, in its coordinates moved by the margin round it.
    private static SKBitmap Alone(Baffleword.App.Controls.AnchorChainBorder chains)
    {
        var bitmap = new SKBitmap((int)Math.Ceiling(chains.Bounds.Width) + (2 * AloneMargin), (int)Math.Ceiling(chains.Bounds.Height) + (2 * AloneMargin));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(AloneMargin, AloneMargin);
        if (chains.Layout is { } layout && Baffleword.App.Effects.ArcadeScope.GetSprites(chains) is { } sprites
            && sprites.TryGet(Baffleword.App.Effects.AnchorChainLayout.Sheet, out Baffleword.Fx.Engine.SpriteSheet? sheet))
        {
            foreach (Baffleword.App.Effects.AnchorChainPiece piece in layout.Pieces)
            {
                sheet.DrawRegion(canvas, 0, Sk(piece.Source), Sk(piece.Destination));
            }
        }

        return bitmap;
    }

    private static SKRect Sk(Rect rect) => new((float)rect.Left, (float)rect.Top, (float)rect.Right, (float)rect.Bottom);

    // One animation frame, rendered: the headless platform runs the animation frames' callbacks only as it renders.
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

    private static SKBitmap Snapshot(Window window)
    {
        RenderHost.Pump(1);
        using Avalonia.Media.Imaging.Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return GameFxScene.Decode(frame);
    }

    private static TheoryData<string, string, int, int> Cases(params (int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, string, int, int>();
        foreach (string look in _looks)
        {
            foreach (string theme in _themes)
            {
                foreach ((int width, int height) in sizes)
                {
                    data.Add(look, theme, width, height);
                }
            }
        }

        return data;
    }

    private static async Task JudgePromptAsync(string lookId, string themeName, int width, int height, CancellationToken cancellationToken)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                RenderLogSink.Instance.Drain();
                HeadlessTestApp.Looks.ShowLook(lookId);
                var stage = new ArcadeStage(bank: [new("hammer", 1)], catalog: ArcadeStage.WithSpawns("""[{ "modifier": "frozen", "chance": 1.0, "maximum": 2 }]"""));
                stage.EconomyStore.State = stage.EconomyStore.State! with { Loadout = ["hammer", null, null] };
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                Window window = RenderHost.Show(view, theme, width, height);
                string label = string.Create(CultureInfo.InvariantCulture, $"{lookId} {themeName} {width} x {height}");
                try
                {
                    RenderHost.Pump(4);
                    game.Slots[0].UseCommand.Execute(null);
                    RenderHost.Pump(4);
                    RawFrame frame = RawFrame.Last(window);
                    frame.SavePng($"arcade/tricks/targeting-{lookId}-{themeName}-{width}x{height}.png");
                    var prompt = RenderHost.Find<Control>(view, control => control.Name == "TargetingPrompt");
                    if (!game.Targeting.IsActive || !prompt.IsEffectivelyVisible)
                    {
                        found.Add($"{label}: the targeting prompt isn't showing");
                    }

                    if (game.Tiles.Count(tile => tile.IsTargetable) != 2)
                    {
                        found.Add($"{label}: {game.Tiles.Count(tile => tile.IsTargetable)} tiles are lit, not the two ice tiles");
                    }

                    found.AddRange(TextContrast.SmallText(window).Select(problem => $"{label}: {problem}"));
                    found.AddRange(LookGates.Outside(window, "18-arcade-game").Select(problem => $"{label}: {problem}"));
                    found.AddRange(TextContrast.Measure(window, frame, redraw: false).Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
                    found.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{label}: {entry}"));
                    return found;
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            cancellationToken);

        problems.Should().BeEmpty();
    }
}
