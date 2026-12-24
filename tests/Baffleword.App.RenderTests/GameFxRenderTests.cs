// <copyright file="GameFxRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Moq;
using SkiaSharp;
using Xunit;

/// <summary>
/// View: the classic board renders its effects headlessly in both themes. The path trail runs beneath the
/// letters, which stay readable over it; the real tiles hop and shake unless reduced motion is on; the toast sparkles
/// and slides (or only fades, with reduced motion). Also captures a traced-and-accepted word frame by frame, measures
/// the layers' warm-up, and checks that the board's effects and motion follow a host's clock.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class GameFxRenderTests
{
    // S T A I N: (0,0) (0,1) (0,2) (1,2) (1,1) on the STAR/ENIL/TOPS/DQuER board.
    private static readonly int[][] _stain = [[0, 0], [0, 1], [0, 2], [1, 2], [1, 1]];

    // S P I L: (2,3) (2,2) (1,2) (1,3), judged not a word.
    private static readonly int[][] _spil = [[2, 3], [2, 2], [1, 2], [1, 3]];

    private static readonly float[] _pixelScales = [1f, 1.5f, 2f];
    private static readonly FxQualityMode[] _tiers = [FxQualityMode.Low, FxQualityMode.High];

    public static TheoryData<string> LookIds => [.. LookGates.LookIds];

    [Fact(Timeout = 60_000)]
    public async Task GameView_WithBothEffectLayers_RendersInBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    using GameFxScene scene = GameFxScene.Show(theme);
                    scene.Trace(_stain, framesPerTile: 3);
                    scene.ViewModel.EndDragSelection();
                    GameFxScene.Run(30);
                    using SKBitmap frame = scene.Capture();

                    foreach ((string layer, Baffleword.Fx.Avalonia.FxLayer fx) in new[] { ("underlay", scene.Underlay), ("overlay", scene.Overlay) })
                    {
                        if (!fx.IsConnected || fx.Diagnostics.LastError is not null || fx.Diagnostics.FramesRendered == 0)
                        {
                            problems.Add($"{name} {layer}: connected={fx.IsConnected} frames={fx.Diagnostics.FramesRendered} error={fx.Diagnostics.LastError}");
                        }
                    }

                    if (scene.Underlay.Diagnostics.CommandsReceived <= scene.Overlay.Diagnostics.CommandsReceived)
                    {
                        problems.Add($"{name}: the trail layer should receive the tracing events the overlay never sees");
                    }

                    problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{name}: {entry}"));
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task DraggingAcrossTheLayeredBoard_StillTracesAndSubmits()
    {
        // The letters and both effect layers sit above the tile faces; none of them may take the pointer.
        (string traced, int submitted, long trailEvents) = await RenderHost.Session.Dispatch(
            () =>
            {
                using GameFxScene scene = GameFxScene.Show(ThemeVariant.Light);
                long before = scene.Underlay.Diagnostics.CommandsPosted;
                Point Center(int row, int column) => scene.FaceInWindow((row * 4) + column).Center;

                scene.Window.MouseDown(Center(0, 0), MouseButton.Left);
                scene.Window.MouseMove(Center(0, 1), RawInputModifiers.LeftMouseButton);
                scene.Window.MouseMove(Center(0, 2), RawInputModifiers.LeftMouseButton);
                string word = scene.ViewModel.CurrentWord;
                scene.Window.MouseUp(Center(0, 2), MouseButton.Left);
                GameFxScene.Run(2);
                int submits = scene.Engine.Invocations.Count(i => i.Method.Name == "SubmitWord" && Equals(i.Arguments[0], "STA"));
                return (word, submits, scene.Underlay.Diagnostics.CommandsPosted - before);
            },
            TestContext.Current.CancellationToken);

        traced.Should().Be("STA");
        submitted.Should().Be(1);
        trailEvents.Should().BeGreaterThanOrEqualTo(7, "three selects, three path updates and the release reach the trail layer");
    }

    [Fact(Timeout = 60_000)]
    public async Task Letters_StayReadable_WhileTheTrailRunsBeneathThem_InBothThemes()
    {
        var report = new StringBuilder();
        report.AppendLine("Tile letters over the path trail (S T A I N held, trail active), measured on the rendered frames:");
        report.AppendLine("theme | tile | letter px | unchanged by the trail | trail px around the letter | letter vs its surround (with the trail)");
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    using GameFxScene scene = GameFxScene.Show(theme);
                    MeasureLettersOverTheTrail(scene, theme, RenderHost.Name(theme), "readability", report, problems);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "readability.txt"), report.ToString().ReplaceLineEndings("\n"), TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report.ToString());
        failures.Should().BeEmpty();
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(LookIds))]
    public async Task Letters_StayReadable_OverTheTrail_DrawnInEachLooksColours(string lookId)
    {
        // The wide trail in the look's own colors, handed to the board's layers as the app hands them.
        var report = new StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"Tile letters over the path trail in {lookId}'s trail colors (S T A I N held, trail active):");
        report.AppendLine("theme | tile | letter px | unchanged by the trail | trail px around the letter | letter vs its surround (with the trail)");
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                HeadlessTestApp.Looks.ShowLook(lookId);
                try
                {
                    foreach (ThemeVariant theme in RenderHost.Themes)
                    {
                        LookVariant variant = theme == ThemeVariant.Dark ? LookVariant.Dark : LookVariant.Light;
                        using GameFxScene scene = GameFxScene.Show(theme);
                        using var trail = new LookTrailColors(HeadlessTestApp.Looks, scene.Effects, () => variant);
                        trail.Start();
                        FxTrailColors? expected = LookTrailColors.ColorsOf(HeadlessTestApp.Looks.Current, variant);
                        if (expected is null || scene.Broadcaster.TrailColors != expected)
                        {
                            problems.Add($"{lookId} {RenderHost.Name(theme)}: the board's layers draw {scene.Broadcaster.TrailColors?.ToString() ?? "the classic trail"}, not the look's colors");
                        }

                        MeasureLettersOverTheTrail(scene, theme, $"{lookId} {RenderHost.Name(theme)}", Path.Combine("looks", lookId, "trail"), report, problems);
                    }
                }
                finally
                {
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        Directory.CreateDirectory(Path.Combine(RenderHost.CaptureDirectory, "looks", lookId));
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "looks", lookId, "trail-readability.txt"), report.ToString().ReplaceLineEndings("\n"), TestContext.Current.CancellationToken);
        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task TileLetters_HaveTileContrast_AndTheTrailHaloContrast_InBothThemes()
    {
        // The letters are drawn by TileGlyph (not TextBlock), so check them here: plain and selected letters against
        // their tile, and against their halo, which is what surrounds them where the trail runs beneath.
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    using GameFxScene scene = GameFxScene.Show(theme);
                    scene.Trace([[0, 0], [0, 1]]);
                    RenderHost.Pump();
                    foreach ((int index, string state) in new[] { (0, "selected"), (5, "plain") })
                    {
                        TileGlyph glyph = scene.Glyph(index);
                        Color fill = RenderHost.Colors(glyph.Foreground!).Single();
                        Color tile = scene.FaceColor(index);
                        Color halo = RenderHost.Colors(glyph.Halo!).Single();
                        double onTile = Wcag.ContrastRatio(fill, tile);
                        double onHalo = Wcag.ContrastRatio(fill, halo);
                        if (onTile < Wcag.MinimumTextContrast || onHalo < Wcag.MinimumTextContrast || glyph.HaloWidth < 1.5)
                        {
                            problems.Add(string.Create(
                                CultureInfo.InvariantCulture,
                                $"{RenderHost.Name(theme)} {state} letter: {Wcag.Hex(fill)} on tile {Wcag.Hex(tile)} = {onTile:F2}:1, on halo {Wcag.Hex(halo)} = {onHalo:F2}:1, halo {glyph.HaloWidth:F1}px"));
                        }
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task BoardJuice_MovesTheRealTiles_UnlessReducedMotionIsOn()
    {
        (Motion full, Motion reduced) = await RenderHost.Session.Dispatch(
            () => (MeasureJuice(reducedMotion: false), MeasureJuice(reducedMotion: true)),
            TestContext.Current.CancellationToken);

        // This test proves the planner's motion reaches the real tiles. How large the sampled values get depends on
        // when headless frames land (slow CI runners skip the peak), so it only requires visible motion; the exact
        // amplitude curves are checked deterministically in TileJuicePlannerTests.
        full.MaxShakeOffset.Should().BeGreaterThan(0.05, "control: a rejected word's tiles shake their heads");
        full.MaxHopScale.Should().BeGreaterThan(1.001, "control: an accepted word's tiles hop");
        full.LetterFollowsFace.Should().BeTrue("the letter moves exactly with its tile face, and both end at rest");
        reduced.MaxShakeOffset.Should().Be(0.0, "reduced motion must not shake the tiles");
        reduced.MaxHopScale.Should().Be(1.0, "reduced motion must not make the tiles hop");
    }

    [Fact(Timeout = 60_000)]
    public async Task Toast_SparklesOverItsBadge_AndOnlyFadesWithReducedMotion()
    {
        (ToastMotion full, ToastMotion reduced) = await RenderHost.Session.Dispatch(
            () =>
            {
                // The first toast in a test process pays one-off costs (its template, its badge, first-run code) while it
                // slides in, which can hide the slide from frames sampled in real time; one is shown and closed first.
                (MainWindow warm, _) = ToastCapture.ShowToast(ThemeVariant.Light, ToastCapture.SampleAchievement);
                warm.Close();
                RenderHost.Pump(1);
                return (MeasureToast(reducedMotion: false), MeasureToast(reducedMotion: true));
            },
            TestContext.Current.CancellationToken);

        full.MaxOffset.Should().BeGreaterThan(10.0, "control: the toast slides in");
        reduced.MaxOffset.Should().BeLessThan(0.01, "reduced motion must stop the toast slide");
        reduced.FinalOpacity.Should().BeApproximately(1.0, 0.001, "the toast still fades in");
        reduced.IsStill.Should().BeTrue();
        foreach (ToastMotion motion in new[] { full, reduced })
        {
            motion.Whooshes.Should().Be(1, "the toast arrives with a whoosh");
            motion.Sparkle.Should().NotBeNull("a gold sparkle bursts over the toast's badge");
            motion.Badge.Contains(new Point(motion.Sparkle!.Position.X, motion.Sparkle.Position.Y)).Should().BeTrue(
                $"the sparkle at {motion.Sparkle.Position} should be over the badge {motion.Badge}");
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task TracedAndAcceptedWord_IsCapturedFrameByFrame_InBothThemes()
    {
        List<string> files = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> saved = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    using GameFxScene scene = GameFxScene.Show(theme);
                    scene.HoldTilesStill();
                    int number = 0;
                    string FileName(string label) => $"fx-{name}-{number++:00}-{label}.png";

                    saved.Add(RenderHost.SaveCapture(scene.Window, FileName("board")));
                    for (int i = 0; i < _stain.Length; i++)
                    {
                        // One tile at a time, as a drag reaches it; each frame is about 100 ms after the tile joined.
                        scene.Trace([_stain[i]], extend: i > 0);
                        GameFxScene.RunFor(TimeSpan.FromMilliseconds(100));
                        saved.Add(RenderHost.SaveCapture(scene.Window, FileName($"trace-{i + 1}")));
                    }

                    // Frames at real times after release (named by the measured time): effects and hops run on real time.
                    scene.ViewModel.EndDragSelection();
                    SaveTimeline(scene.Window, FileName, "accept", [40, 120, 250, 450, 750, 1200], saved);

                    scene.Engine.Setup(e => e.SubmitWord("SPIL")).Returns(new WordResult("SPIL", WordStatus.NotInDictionary, 0));
                    scene.Trace(_spil, framesPerTile: 4);
                    saved.Add(RenderHost.SaveCapture(scene.Window, FileName("reject-traced")));
                    scene.ViewModel.EndDragSelection();
                    SaveTimeline(scene.Window, FileName, "reject", [50, 150, 350], saved);
                }

                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    (MainWindow window, Baffleword.App.Services.ToastService toasts) = ToastCapture.ShowWindow(theme, new FxService());
                    try
                    {
                        int number = 0;
                        string name = RenderHost.Name(theme);
                        toasts.Show(ToastCapture.SampleAchievement);
                        SaveTimeline(window, label => $"fx-{name}-toast-{number++:00}-{label}.png", "toast", [120, 330, 520, 900], saved);
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                RenderLogSink.Instance.Drain();
                return saved;
            },
            TestContext.Current.CancellationToken);

        files.Should().HaveCount(2 * (16 + 4));
        files.Should().OnlyContain(f => File.Exists(f) && new FileInfo(f).Length > 0);
    }

    [Fact(Timeout = 60_000)]
    public async Task OnTheHostsClock_TheBoardsEffectsAndMotion_MoveWithIt_AndNotWithRealTime()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                using GameFxScene scene = GameFxScene.Show(ThemeVariant.Light, steppedClock: true);
                BoardRotationAnimator turn = scene.View.RotationAnimator;

                // A word hops its tiles and bursts, a hint glows and the board starts a turn, at the clock's time zero.
                // (The burst's particles are counted while the clock is stopped: none may come or go.)
                scene.Trace(_stain);
                scene.ViewModel.EndDragSelection();
                scene.Effects.HintPulse(15);
                scene.ViewModel.RotateCommand.Execute(null);
                scene.RenderNow();
                BoardMoment start = BoardMoment.Of(scene);

                // Real time passes, longer than the hop and the turn last, but the clock does not: nothing moves.
                GameFxScene.RunFor(TimeSpan.FromSeconds(0.5));
                BoardMoment held = BoardMoment.Of(scene);
                if (held != start)
                {
                    problems.Add($"real time moved the board on a stopped clock: {start} became {held}");
                }

                // Each step moves everything by one step: the turn is exactly where its curve puts it at that time.
                const int Steps = 9;
                scene.Step(Steps);
                BoardMoment moved = BoardMoment.Of(scene);
                double expected = 90 * BoardRotationMotion.Ease(TimeSpan.FromTicks(GameFxScene.SteppedFrame.Ticks * Steps) / turn.Duration);
                if (Math.Abs(turn.VisualDegrees - expected) > 1e-9)
                {
                    problems.Add(string.Create(CultureInfo.InvariantCulture, $"after {Steps} steps the board is turned {turn.VisualDegrees:F6} degrees, not {expected:F6}"));
                }

                if (Math.Abs(moved.HopScaleY - start.HopScaleY) < 1e-9 || Math.Abs(moved.HintGlow - start.HintGlow) < 1e-6f)
                {
                    problems.Add($"the steps did not move the hop and the hint glow: {start} became {moved}");
                }

                // Stepped past their ends, the hop and the turn are over.
                scene.Step(30);
                BoardMoment after = BoardMoment.Of(scene);
                if (turn.IsTurning || Math.Abs(after.HopScaleX - 1) > 1e-9 || Math.Abs(after.HopScaleY - 1) > 1e-9)
                {
                    problems.Add($"stepped past their ends, the turn and the hop still run: {after}, turning {turn.IsTurning}");
                }

                if (scene.Overlay.Diagnostics.LastError is not null || scene.Underlay.Diagnostics.LastError is not null)
                {
                    problems.Add("an effect layer failed on the stepped clock");
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task Warmup_RunsEveryBoardPresetOnce_AfterTheFirstFrame_AndIsMeasured()
    {
        string report = await RenderHost.Session.Dispatch(
            () =>
            {
                var text = new StringBuilder();
                text.AppendLine("Baffleword board effects warm-up cost");
                text.AppendLine(CultureInfo.InvariantCulture, $"date: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
                text.AppendLine(CultureInfo.InvariantCulture, $"machine: {Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown"}, {Environment.ProcessorCount} logical CPUs, {Environment.OSVersion}");
                text.AppendLine();
                text.AppendLine("1. In the real GameView (headless Avalonia, Skia raster: Auto resolves to the Low tier), on the render thread,");
                text.AppendLine("   requested one frame after the board first renders. Three fresh boards per theme; the first is the cold start.");
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    for (int run = 0; run < 3; run++)
                    {
                        using GameFxScene scene = GameFxScene.Show(theme);
                        FxWarmupReport underlay = scene.Underlay.Diagnostics.LastWarmup!;
                        FxWarmupReport overlay = scene.Overlay.Diagnostics.LastWarmup!;
                        underlay.PresetIds.Should().Equal(FxLayerRole.BoardUnderlay.Presets.Select(p => p.Id));
                        overlay.PresetIds.Should().Equal(FxLayerRole.BoardOverlay.Presets.Select(p => p.Id));
                        text.AppendLine(CultureInfo.InvariantCulture, $"   {RenderHost.Name(theme),-5} run {run + 1}: underlay {Ms(underlay.Elapsed)} ({underlay.PresetIds.Length} presets, {underlay.Width}x{underlay.Height} px), overlay {Ms(overlay.Elapsed)} ({overlay.PresetIds.Length} presets), total {Ms(underlay.Elapsed + overlay.Elapsed)}");
                    }
                }

                text.AppendLine();
                text.AppendLine("2. The same presets warmed offscreen at the board layers' size (520x520 DIP), raster canvas, cold engine each time.");
                text.AppendLine("   High on a raster canvas is the CPU worst case (SkSL and blur on the CPU); on a GPU desktop the work moves to the GPU.");
                foreach (float scale in _pixelScales)
                {
                    foreach (FxQualityMode quality in _tiers)
                    {
                        TimeSpan cold = TimeSpan.Zero;
                        List<TimeSpan> warm = [];
                        for (int run = 0; run < 4; run++)
                        {
                            TimeSpan elapsed = OffscreenWarmup(FxLayerRole.BoardUnderlay, quality, scale) + OffscreenWarmup(FxLayerRole.BoardOverlay, quality, scale);
                            if (run == 0)
                            {
                                cold = elapsed;
                            }
                            else
                            {
                                warm.Add(elapsed);
                            }
                        }

                        warm.Sort();
                        text.AppendLine(CultureInfo.InvariantCulture, $"   scale {scale:0.0} {quality,-4}: first {Ms(cold)}, then median {Ms(warm[warm.Count / 2])}");
                    }
                }

                RenderLogSink.Instance.Drain();
                return text.ToString();
            },
            TestContext.Current.CancellationToken);

        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "warmup-cost.txt"), report.ReplaceLineEndings("\n"), TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report);
    }

    private static void SaveTimeline(TopLevel window, Func<string, string> fileName, string label, int[] milliseconds, List<string> saved)
    {
        // Frames are kept in memory and written afterwards, so saving one does not delay the next.
        var clock = Stopwatch.StartNew();
        List<(Avalonia.Media.Imaging.Bitmap Frame, long Milliseconds)> frames = [];
        try
        {
            foreach (int target in milliseconds)
            {
                while (clock.Elapsed.TotalMilliseconds < target)
                {
                    GameFxScene.Run(1);
                }

                Avalonia.Media.Imaging.Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
                frames.Add((frame, (long)clock.Elapsed.TotalMilliseconds));
            }

            Directory.CreateDirectory(RenderHost.CaptureDirectory);
            foreach ((Avalonia.Media.Imaging.Bitmap frame, long elapsed) in frames)
            {
                string path = Path.Combine(RenderHost.CaptureDirectory, fileName(string.Create(CultureInfo.InvariantCulture, $"{label}-{elapsed:0000}ms")));
                frame.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                saved.Add(path);
            }
        }
        finally
        {
            foreach ((Avalonia.Media.Imaging.Bitmap frame, _) in frames)
            {
                frame.Dispose();
            }
        }
    }

    private static string Ms(TimeSpan elapsed) => string.Create(CultureInfo.InvariantCulture, $"{elapsed.TotalMilliseconds,6:F1} ms");

    // Traces S T A I N, then compares the board with and without its effect layers: each letter keeps 97% of its pixels,
    // the trail runs beneath it, the letter reaches 3:1 against what surrounds it, and the trail joins every pair of
    // tiles. The two captures are saved under the folder given.
    private static void MeasureLettersOverTheTrail(GameFxScene scene, ThemeVariant theme, string name, string folder, StringBuilder report, List<string> problems)
    {
        scene.Trace(_stain, framesPerTile: 2);
        GameFxScene.Run(24);
        using SKBitmap withTrail = scene.Capture();
        string themeName = RenderHost.Name(theme);
        RenderHost.SaveCapture(scene.Window, folder == "readability" ? $"readability-{themeName}-with-trail.png" : Path.Combine(folder, $"{themeName}-with-trail.png"));

        // The reference hides both effect layers, so it shows the letters untouched whichever layer the trail is drawn on.
        scene.Underlay.IsVisible = false;
        scene.Overlay.IsVisible = false;
        RenderHost.Pump();
        using SKBitmap withoutTrail = scene.Capture();
        RenderHost.SaveCapture(scene.Window, folder == "readability" ? $"readability-{themeName}-without-trail.png" : Path.Combine(folder, $"{themeName}-without-trail.png"));

        Color letter = RenderHost.Resource<ISolidColorBrush>("SelectedTileTextBrush", theme).Color;
        Color halo = RenderHost.Resource<ISolidColorBrush>("SelectedTileTextHaloBrush", theme).Color;
        foreach (int[] cell in _stain)
        {
            int index = (cell[0] * 4) + cell[1];
            LetterReadability result = Readability.Measure(withoutTrail, withTrail, scene.FaceInWindow(index), letter, halo);
            string tile = $"{name} tile {scene.ViewModel.Tiles[index].Letter}";
            report.AppendLine(CultureInfo.InvariantCulture, $"{name} | {scene.ViewModel.Tiles[index].Letter} | {result.GlyphPixels} | {result.KeptFraction:P1} | {result.TrailPixelsAroundLetter} | {Wcag.Hex(letter)} on {Wcag.Hex(result.Ring)} = {result.RingContrast:F2}:1");
            if (result.GlyphPixels < 20)
            {
                problems.Add($"{tile}: only {result.GlyphPixels} letter pixels found without the trail");
            }

            if (result.KeptFraction < 0.97)
            {
                problems.Add($"{tile}: the trail covers the letter ({result.KeptFraction:P1} of its pixels unchanged)");
            }

            if (result.TrailPixelsAroundLetter < 30)
            {
                problems.Add($"{tile}: the trail does not run beneath the letter ({result.TrailPixelsAroundLetter} changed pixels around it)");
            }

            if (result.RingContrast < Wcag.MinimumLargeTextContrast)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{tile}: letter against its surround over the trail is {result.RingContrast:F2}:1"));
            }
        }

        for (int i = 1; i < _stain.Length; i++)
        {
            Point a = scene.FaceInWindow((_stain[i - 1][0] * 4) + _stain[i - 1][1]).Center;
            Point b = scene.FaceInWindow((_stain[i][0] * 4) + _stain[i][1]).Center;
            var mid = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            if (Readability.Difference(withTrail, withoutTrail, mid, radius: 2) < 40)
            {
                problems.Add($"{name}: no trail between path tiles {i - 1} and {i}");
            }
        }
    }

    private static TimeSpan OffscreenWarmup(FxLayerRole role, FxQualityMode quality, float scale)
    {
        FxEngineOptions options = role.CreateEngineOptions(warmupOnFirstFrame: false) with
        {
            Quality = quality,
            AllowShadersOnRaster = quality == FxQualityMode.High,
        };
        using var engine = new FxEngine(options);
        var stopwatch = Stopwatch.StartNew();
        engine.Warmup(new FxRenderContext(null, 520f, 520f, scale));
        return stopwatch.Elapsed;
    }

    private static Motion MeasureJuice(bool reducedMotion)
    {
        using GameFxScene scene = GameFxScene.Show(ThemeVariant.Light, reducedMotion);
        scene.Engine.Setup(e => e.SubmitWord("SPIL")).Returns(new WordResult("SPIL", WordStatus.NotInDictionary, 0));

        // Every value the tiles' transforms take is recorded as it is set, so the measurement does not depend on how
        // the headless frames line up with the motion. Index 0 is the face, index 1 the letter slot, per tile.
        var shakes = new Dictionary<(int Tile, int Part), double>();
        var hops = new Dictionary<(int Tile, int Part), double>();
        List<IDisposable> watches = [];
        for (int tile = 0; tile < 16; tile++)
        {
            Visual[] parts = [scene.Face(tile), (Visual)scene.Glyph(tile).Parent!];
            for (int part = 0; part < parts.Length; part++)
            {
                (TranslateTransform shift, ScaleTransform scale) = GameFxScene.Juice(parts[part]);
                (int, int) key = (tile, part);
                shakes[key] = 0;
                hops[key] = 1;
                watches.Add(shift.GetObservable(TranslateTransform.XProperty).Subscribe(new Watch(x => shakes[key] = Math.Max(shakes[key], Math.Abs(x)))));
                watches.Add(scale.GetObservable(ScaleTransform.ScaleYProperty).Subscribe(new Watch(y => hops[key] = Math.Max(hops[key], y))));
            }
        }

        try
        {
            scene.Trace(_spil);
            scene.ViewModel.EndDragSelection();
            GameFxScene.RunFor(TimeSpan.FromMilliseconds(600));
            scene.Trace(_stain);
            scene.ViewModel.EndDragSelection();
            GameFxScene.RunFor(TimeSpan.FromMilliseconds(700));
        }
        finally
        {
            foreach (IDisposable watch in watches)
            {
                watch.Dispose();
            }
        }

        bool follows = Enumerable.Range(0, 16).All(tile =>
            Math.Abs(shakes[(tile, 0)] - shakes[(tile, 1)]) < 1e-9 && Math.Abs(hops[(tile, 0)] - hops[(tile, 1)]) < 1e-9);
        bool resting = Enumerable.Range(0, 16).All(tile =>
        {
            (TranslateTransform shift, ScaleTransform scale) = GameFxScene.Juice(scene.Face(tile));
            return Math.Abs(shift.X) < 1e-9 && Math.Abs(scale.ScaleX - 1) < 1e-9 && Math.Abs(scale.ScaleY - 1) < 1e-9;
        });
        return new Motion(shakes.Values.Max(), hops.Values.Max(), follows && resting);
    }

    private static ToastMotion MeasureToast(bool reducedMotion)
    {
        var effects = new FxService();
        effects.SetReducedMotion(reducedMotion);
        var audio = new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock };
        (MainWindow window, Baffleword.App.Services.ToastService toasts) = ToastCapture.ShowWindow(ThemeVariant.Light, effects, audio.Object);
        var spy = new SparkleSpy();
        using IDisposable membership = FxScope.GetBroadcaster(window)!.Join(spy, FxLayerRole.Toast);
        try
        {
            toasts.Show(ToastCapture.SampleAchievement);
            double maxOffset = 0;
            Border? toast = null;
            for (int frame = 0; frame < 40 && (spy.Sparkle is null || frame < 30); frame++)
            {
                GameFxScene.Run(1);
                toast ??= RenderHost.FindAll<Border>(window, b => b.Classes.Contains("toast")).FirstOrDefault();
                if (toast is not null)
                {
                    maxOffset = Math.Max(maxOffset, Math.Abs(ToastCapture.OffsetX(toast)));
                }
            }

            toast.Should().NotBeNull();
            Image badge = RenderHost.Find<Image>(toast!, i => i.Classes.Contains("badge"));
            Point badgeOrigin = badge.TranslatePoint(default, window)!.Value;
            int whooshes = audio.Object.SoundEffects is { } sfx
                ? Mock.Get(sfx).Invocations.Count(i => i.Method.Name == nameof(ISoundEffectPlayer.Play) && Equals(i.Arguments[0], SoundEffect.ToastWhoosh))
                : 0;
            return new ToastMotion(maxOffset, toast!.Opacity, toast.Classes.Contains(MotionAwareTemplate.StillClass), whooshes, spy.Sparkle, new Rect(badgeOrigin, badge.Bounds.Size));
        }
        finally
        {
            window.Close();
            RenderHost.Pump(1);
        }
    }

    private readonly record struct Motion(double MaxShakeOffset, double MaxHopScale, bool LetterFollowsFace);

    // Where the board is at one moment: the turn, the S tile's hop, the hint's glow and the burst's particles.
    private readonly record struct BoardMoment(double TurnDegrees, double HopScaleX, double HopScaleY, float HintGlow, int Particles)
    {
        public static BoardMoment Of(GameFxScene scene)
        {
            ScaleTransform hop = GameFxScene.Juice(scene.Face(0)).Scale;
            return new BoardMoment(scene.View.RotationAnimator.VisualDegrees, hop.ScaleX, hop.ScaleY, scene.Underlay.Diagnostics.HintGlow, scene.Overlay.Diagnostics.ParticleCount);
        }
    }

    private sealed record ToastMotion(double MaxOffset, double FinalOpacity, bool IsStill, int Whooshes, AchievementSparkleCommand? Sparkle, Rect Badge);

    private sealed class Watch(Action<double> onNext) : IObserver<double>
    {
        public void OnCompleted()
        {
            // Nothing to do: the transform outlives the measurement.
        }

        public void OnError(Exception error)
        {
            // Property observables do not fail.
        }

        public void OnNext(double value) => onNext(value);
    }

    private sealed class SparkleSpy : IFxCommandSink
    {
        public AchievementSparkleCommand? Sparkle { get; private set; }

        public void Post(FxCommand command)
        {
            if (command is AchievementSparkleCommand sparkle)
            {
                Sparkle = sparkle;
            }
        }
    }
}
