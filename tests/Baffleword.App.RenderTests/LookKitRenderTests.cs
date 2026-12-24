// <copyright file="LookKitRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.Views;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using Baffleword.Fx.Scenes;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

/// <summary>
/// The look kit on screen: 9-slice frames drawn crisp from 2x art with their states and a keyboard focus ring, their
/// content kept off the art's rim, living
/// scenes cropped per aspect and still under reduced motion, a look swap that re-skins an open screen and frees the
/// old pictures, the display headings, and the bundled fonts every text renders in.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class LookKitRenderTests
{
    private static readonly SKColor _topLeft = new(220, 40, 40);
    private static readonly SKColor _topRight = new(40, 170, 60);
    private static readonly SKColor _bottomLeft = new(40, 70, 220);
    private static readonly SKColor _bottomRight = new(230, 200, 30);
    private static readonly SKColor _edge = new(120, 60, 160);
    private static readonly SKColor _centre = new(250, 250, 250);
    private static readonly SKColor _night = new(30, 34, 52);

    [Fact(Timeout = 60_000)]
    public async Task ANineSliceFrame_DrawsItsCornersCrispAtTheirSize_AndFillsTheRest()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                using FrameSkin skin = QuadrantSkin();
                var frame = new NineSliceFrame { Skin = skin, Width = 120, Height = 80, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Margin = new Thickness(20) };
                Window window = RenderHost.Show(new Border { Child = frame }, ThemeVariant.Light, 200, 160);
                try
                {
                    RawFrame pixels = RawFrame.Capture(window);

                    // 16 px insets of 2x art: 8 x 8 px corners, every pixel of them the corner's color.
                    Expect(20, 20, _topLeft, "top-left corner, outer pixel");
                    Expect(27, 27, _topLeft, "top-left corner, inner pixel");
                    Expect(132, 20, _topRight, "top-right corner");
                    Expect(20, 92, _bottomLeft, "bottom-left corner");
                    Expect(139, 99, _bottomRight, "bottom-right corner, last pixel");
                    Expect(80, 22, _edge, "top edge, stretched");
                    Expect(23, 60, _edge, "left edge, stretched");
                    Expect(80, 60, _centre, "center");
                    frame.Pieces.Should().HaveCount(9);

                    // No seams: across the frame, every pixel between the left edge and the center is the edge's color,
                    // the center's, or a blend of the two where the pieces meet; never the background showing through.
                    for (int x = 21; x < 139; x++)
                    {
                        Color shown = pixels.Pixel(x, 60);
                        if (DistanceToGradient(shown, ToColor(_edge), ToColor(_centre)) > 12)
                        {
                            problems.Add(string.Create(CultureInfo.InvariantCulture, $"a seam at ({x}, 60): {Wcag.Hex(shown)}"));
                            break;
                        }
                    }

                    void Expect(int x, int y, SKColor color, string what)
                    {
                        Color shown = pixels.Pixel(x, y);
                        int distance = Math.Abs(shown.R - color.Red) + Math.Abs(shown.G - color.Green) + Math.Abs(shown.B - color.Blue);
                        if (distance > 6)
                        {
                            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{what} at ({x}, {y}) is {Wcag.Hex(shown)}, expected #{color.Red:X2}{color.Green:X2}{color.Blue:X2}"));
                        }
                    }
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task ANineSliceFrame_KeepsItsContentOffTheSkinsRim_WhereTheRimIsWiderThanItsOwnPadding_AndANarrowOneKeepsItsWidth()
    {
        (Rect[] Content, Size[] Frames, Rect Unskinned) placed = await RenderHost.Session.Dispatch(
            () =>
            {
                // The skin's rim reaches 16, 12, 8 and 4 px of 2x art in: 8, 6, 4 and 2 px on screen. Drawn narrow, it
                // clears its corners downwards instead: 6, 14, 6 and 10 px, so 3, 7, 3 and 5 on screen.
                using FrameSkin skin = QuadrantSkin(new Thickness(16, 12, 8, 4), new Thickness(6, 14, 6, 10));
                Border[] content = [new() { Width = 40, Height = 20 }, new() { Width = 40, Height = 20 }, new() { Width = 40, Height = 20 }];
                NineSliceFrame[] frames =
                [
                    new() { Skin = skin, Padding = new Thickness(1), Child = content[0], HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left },
                    new() { Skin = skin, Padding = new Thickness(16, 3, 16, 3), Child = content[1], HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left },
                    new() { Skin = skin, IsNarrow = true, Padding = new Thickness(1), Child = content[2], HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left },
                ];
                var panel = new StackPanel { Spacing = 4 };
                panel.Children.AddRange(frames);
                Window window = RenderHost.Show(panel, ThemeVariant.Light, 300, 200);
                try
                {
                    Rect[] laidOut = [.. content.Select(child => child.Bounds)];
                    Size[] sizes = [.. frames.Select(frame => frame.Bounds.Size)];

                    // Without a skin the frame's own padding is all there is.
                    frames[0].Skin = null;
                    RenderHost.Pump(1);
                    return (laidOut, sizes, content[0].Bounds);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        placed.Content[0].Should().Be(new Rect(8, 6, 40, 20), "the rim is wider than a 1 px padding on every side");
        placed.Frames[0].Should().Be(new Size(8 + 40 + 4, 6 + 20 + 2));
        placed.Content[1].Should().Be(new Rect(16, 6, 40, 20), "each side keeps the larger of the frame's padding and the rim");
        placed.Frames[1].Should().Be(new Size(16 + 40 + 16, 6 + 20 + 3));
        placed.Content[2].Should().Be(new Rect(3, 7, 40, 20), "a narrow frame clears the corners above and below its content");
        placed.Frames[2].Should().Be(new Size(3 + 40 + 3, 7 + 20 + 5));
        placed.Unskinned.Should().Be(new Rect(1, 1, 40, 20), "a frame without a skin keeps only its own padding");
    }

    [Fact(Timeout = 60_000)]
    public async Task ButtonFrames_ShowEachStateInTheLooksArt_OrATintOfIt()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                var primary = new Button { Content = "Play", Classes = { "primary" }, Width = 220 };
                var secondary = new Button { Content = "Settings", Classes = { "secondary" }, Width = 220, Margin = new Thickness(0, 12, 0, 0) };
                var off = new Button { Content = "Off", Classes = { "secondary" }, Width = 220, Margin = new Thickness(0, 12, 0, 0), IsEnabled = false };
                var panel = new StackPanel { Margin = new Thickness(40), Children = { primary, secondary, off } };
                Window window = RenderHost.Show(panel, ThemeVariant.Light, 400, 320);
                try
                {
                    NineSliceFrame primaryFrame = Frame(primary);
                    NineSliceFrame secondaryFrame = Frame(secondary);
                    Color restColour = Centre(secondaryFrame);

                    window.MouseMove(Centre(window, secondary));
                    RenderHost.Pump();
                    Check(secondaryFrame.State == FrameVisualState.Hover && secondaryFrame.CurrentArt == FrameArt.HoverTint, "a hovered secondary button draws the brightened tint of its art");
                    Check(Centre(secondaryFrame) != restColour, "the hover tint shows on screen");

                    window.MouseMove(Centre(window, primary));
                    window.MouseDown(Centre(window, primary), MouseButton.Left);
                    RenderHost.Pump();
                    Check(primaryFrame.State == FrameVisualState.Pressed && primaryFrame.CurrentArt == FrameArt.Pressed, "the pressed primary button draws the look's own pressed art");
                    window.MouseUp(Centre(window, primary), MouseButton.Left);

                    NineSliceFrame offFrame = Frame(off);
                    Check(offFrame.State == FrameVisualState.Disabled && offFrame.CurrentArt == FrameArt.DisabledTint, "a disabled button draws the grayed tint");

                    void Check(bool condition, string what)
                    {
                        if (!condition)
                        {
                            problems.Add($"expected {what}");
                        }
                    }
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task TheFocusRing_ShowsForTheKeyboard_AndNotForThePointer_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Window window = RenderHost.Show(new MainMenuView { DataContext = Screens.MainMenu() }, theme, 800, 600);
                    try
                    {
                        List<Button> buttons = RenderHost.FindAll<Button>(window, b => b.IsEffectivelyVisible);
                        Button play = buttons.Single(button => button.Name == "PlayButton");
                        buttons[1].Focus(NavigationMethod.Tab);
                        window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
                        window.KeyRelease(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
                        RenderHost.Pump();
                        string? playRing = FocusRings.Problem(window, Frame(play), theme);
                        if (playRing is not null)
                        {
                            problems.Add($"{name}: {playRing}");
                        }

                        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                        window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                        RenderHost.Pump();
                        if (window.FocusManager?.GetFocusedElement() is not Button focused)
                        {
                            problems.Add($"{name}: Tab moves focus to a menu button");
                            continue;
                        }

                        if (!TitleLinkRingVisible(window, focused))
                        {
                            problems.Add($"{name}: the title link has no visible keyboard focus border");
                        }

                        RenderHost.SaveCapture(window, $"{name}-focus-ring-main-menu.png");

                        // A click focuses too, but shows no ring: the ring is for the keyboard.
                        Button clicked = buttons[^1];
                        window.MouseDown(Centre(window, clicked), MouseButton.Left);
                        window.MouseUp(Centre(window, clicked), MouseButton.Left);
                        RenderHost.Pump();
                        if (TitleLinkRingVisible(window, clicked) || TitleLinkRingVisible(window, focused))
                        {
                            problems.Add($"{name}: a pointer click shows no focus ring, and the keyboard ring moves away");
                        }
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task ALivingScene_CoverCropsEachAspect_AroundItsSafeArea()
    {
        // A 3:2 master with bands just inside what 16:9 crops (70 of 80 px top and bottom) and 4:3 crops (75 of 85 px
        // each side): each aspect shows exactly the bands it should.
        using SceneAsset asset = BandedScene();
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach ((int width, int height, bool top, bool sides) in new[] { (1280, 720, false, true), (1280, 800, true, true), (1024, 768, true, false), (1200, 800, true, true) })
                {
                    var scene = new LivingScene { Scene = asset, ReducedMotion = true };
                    Window window = RenderHost.Show(scene, ThemeVariant.Light, width, height);
                    try
                    {
                        RenderHost.PumpUntil(() => scene.Diagnostics.FramesRendered > 0, "the scene's first frame");
                        RenderHost.Pump();
                        RawFrame pixels = RawFrame.Capture(window);
                        string label = $"{width} x {height}";
                        Expect(top, Near(pixels.Pixel(width / 2, 1), _topLeft), $"{label}: the top band shows {(top ? string.Empty : "not ")}at the top");
                        Expect(sides, Near(pixels.Pixel(1, height / 2), _topRight), $"{label}: the side band shows {(sides ? string.Empty : "not ")}at the left");
                        Expect(true, Near(pixels.Pixel(width / 2, height / 2), _centre), $"{label}: the middle of the picture fills the middle of the screen");
                        RenderHost.SaveCapture(window, $"scene-crop-{width}x{height}.png");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }

                    void Expect(bool wanted, bool shown, string what)
                    {
                        if (wanted != shown)
                        {
                            problems.Add(what);
                        }
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task UnderReducedMotion_TheSceneIsAStillPicture_ThatCostsNothingOnceDrawn()
    {
        using SceneAsset asset = BandedScene(withDepth: true, ambient: AmbientPresets.DustMotesId, fill: _night);
        (int movingChanges, int stillChanges, int stillParticles, long framesWhileStill, bool drifted) = await RenderHost.Session.Dispatch(
            () =>
            {
                int moving = Watch(reducedMotion: false, out _, out _, out _);
                int still = Watch(reducedMotion: true, out int particles, out long frames, out bool drift);
                return (moving, still, particles, frames, drift);
            },
            TestContext.Current.CancellationToken);

        movingChanges.Should().BeGreaterThan(0, "control: the dust motes drift through the scene");
        stillChanges.Should().Be(0, "reduced motion shows a still picture");
        stillParticles.Should().Be(0);
        drifted.Should().BeFalse();
        framesWhileStill.Should().BeLessThanOrEqualTo(1, "a still scene stops ticking once it is drawn");

        int Watch(bool reducedMotion, out int particles, out long frames, out bool drift)
        {
            var scene = new LivingScene { Scene = asset, ReducedMotion = reducedMotion, QualityMode = FxQualityMode.High, AllowShadersOnRaster = true };
            Window window = RenderHost.Show(scene, ThemeVariant.Light, 960, 600);
            try
            {
                RenderHost.PumpUntil(() => scene.Diagnostics.FramesRendered > 0, "the scene's first frame");
                GameFxScene.RunFor(TimeSpan.FromMilliseconds(200));
                RawFrame first = RawFrame.Capture(window);
                long before = scene.Diagnostics.FramesRendered;
                GameFxScene.RunFor(TimeSpan.FromMilliseconds(600));
                RawFrame second = RawFrame.Capture(window);
                particles = scene.Diagnostics.ParticleCount;
                frames = scene.Diagnostics.FramesRendered - before;
                drift = scene.Diagnostics.Drifted;
                return first.ChangedPixels(second, new Rect(0, 0, 960, 600));
            }
            finally
            {
                window.Close();
                RenderHost.Pump(1);
            }
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task LowQuality_KeepsTheSceneStill_WithFewerParticles_WhereHighDrifts()
    {
        using SceneAsset asset = BandedScene(withDepth: true, ambient: AmbientPresets.DustMotesId);
        (SceneRun high, SceneRun low) = await RenderHost.Session.Dispatch(
            () => (Run(FxQualityMode.High), Run(FxQualityMode.Low)),
            TestContext.Current.CancellationToken);

        high.Drifted.Should().BeTrue("control: at High, with shaders and a depth map, the scene drifts");
        low.Drifted.Should().BeFalse("Low quality never drifts");
        low.Particles.Should().BeGreaterThan(0).And.BeLessThan(high.Particles, "Low shows fewer particles");
        low.Quality.Should().Be(FxQuality.Low);

        SceneRun Run(FxQualityMode mode)
        {
            var scene = new LivingScene { Scene = asset, QualityMode = mode, AllowShadersOnRaster = true };
            Window window = RenderHost.Show(scene, ThemeVariant.Light, 1280, 800);
            try
            {
                RenderHost.PumpUntil(() => scene.Diagnostics.FramesRendered > 2, "the scene's frames");
                GameFxScene.RunFor(TimeSpan.FromMilliseconds(300));
                return new SceneRun(scene.Diagnostics.Drifted, scene.Diagnostics.ParticleCount, scene.Diagnostics.Quality);
            }
            finally
            {
                window.Close();
                RenderHost.Pump(1);
            }
        }
    }

    [Theory(Timeout = 60_000)]
    [InlineData("glacier-peaks")]
    [InlineData("storm-coast")]
    public async Task AtHighQuality_AShippedLooksScene_WithItsSheetParticles_StaysWithinItsFrameBudget_AtSteamDeckSize(string lookId)
    {
        // The software renderer draws scenes without the drift shader (SkSL on the CPU costs 10 to 30 ms a frame); this
        // is the path a machine without a GPU takes. A frame is the composed picture plus the look's own particles,
        // drawn from its sheet (the two looks with the most of them: Glacier Peaks' snow and Storm Coast's rain). The
        // median frame is judged, so a garbage collection or a busy neighbor on a shared machine can't fail the run.
        // On a shared CI runner the time is only reported (FrameBudget); the controls and the
        // zero-allocation check hold everywhere.
        const double Budget = 8;
        LookDefinition look = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder).Looks.Single(candidate => candidate.Id == lookId);
        using SceneAsset asset = new LookAssetLoader(NullLogger<LookAssetLoader>.Instance).CreateScene(look, look.Scene.Image, look.Scene.Depth, look.Variants[0], $"{lookId}/budget");
        (double median, double mean, long allocated, int frames, int particles) = await RenderHost.Session.Dispatch(
            () =>
            {
                var scene = new LivingScene { Scene = asset, QualityMode = FxQualityMode.High };
                Window window = RenderHost.Show(scene, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.PumpUntil(() => scene.Diagnostics.FramesRendered > 3, "the scene's frames");
                    scene.Diagnostics.ResetFrameSamples();
                    GameFxScene.RunFor(TimeSpan.FromSeconds(1));

                    // The control: the particles keep the scene ticking, however few frames a busy machine draws in a second.
                    RenderHost.PumpUntil(() => scene.Diagnostics.RecentFrameMilliseconds().Length > 10, "the particles to keep the scene ticking");
                    double[] times = scene.Diagnostics.RecentFrameMilliseconds();
                    long[] bytes = scene.Diagnostics.RecentFrameAllocations();
                    return (times.Order().ElementAt(times.Length / 2), times.Average(), bytes.Order().ElementAt(bytes.Length / 2), times.Length, scene.Diagnostics.ParticleCount);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        string report = string.Create(CultureInfo.InvariantCulture, $"{lookId} scene frame at 1280 x 800, High, software renderer, {particles} sheet particles: {median:F2} ms median, {mean:F2} ms mean over {frames} frames (budget {Budget} ms, {FrameBudget.Where(FrameBudget.OnSharedRunner)}), median allocation {allocated} bytes per frame.\n");
        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, $"scene-frame-budget-{lookId}.txt"), report, TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report);
        particles.Should().BeGreaterThan(0, "control: the look's own particles run");
        FrameBudget.Check(median, Budget, "the scene takes under half of a 60 fps frame, leaving the rest to the screen");
        allocated.Should().Be(0, "a still frame with particles allocates nothing");
    }

    [Fact(Timeout = 60_000)]
    public async Task SwappingTheLook_ReskinsAnOpenScreen_AndFreesTheOldPictures()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];

                // A round look swapped for another: the menu look's own pictures stay loaded while a round shows, so the swap that frees pictures is one round look for the next.
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Tournament));
                var view = new SettingsView { DataContext = Screens.Settings(ThemePreference.Light) };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 900, 700);
                try
                {
                    NineSliceFrame card = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "SettingsCard");
                    LivingScene scene = RenderHost.Find<LivingScene>(window);
                    RenderHost.PumpUntil(() => scene.Diagnostics.HasTextures, "the menu scene's pictures");
                    FrameSkin menuCard = card.Skin!;
                    SceneAsset menuScene = scene.Scene!;
                    SceneTextures menuPictures = menuScene.DecodedTextures!;
                    Color before = Spot(card);
                    long released = scene.Diagnostics.LeasesReleased;

                    HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Casual));
                    RenderHost.PumpUntil(() => scene.Diagnostics.LeasesReleased > released, "the old scene's release");
                    RenderHost.Pump();

                    Expect(!ReferenceEquals(card.Skin, menuCard) && card.Skin is { IsDisposed: false }, "the card draws the café's frame");
                    Expect(menuCard.IsDisposed, "the Tournament look's frame pictures are freed");
                    Expect(!ReferenceEquals(scene.Scene, menuScene), "the scene shows the café");
                    Expect(menuScene.IsDisposed && menuPictures.IsFreed, "the Tournament look's scene pictures are freed once nothing draws them");
                    Expect(Spot(card) != before, "the card's pixels change with the look");
                    RenderHost.SaveCapture(window, "look-swap-casual-cafe.png");

                    void Expect(bool condition, string what)
                    {
                        if (!condition)
                        {
                            problems.Add($"expected {what}");
                        }
                    }

                    Color Spot(NineSliceFrame frame)
                    {
                        Point spot = frame.TranslatePoint(new Point(frame.Bounds.Width / 2, frame.Bounds.Height - 8), window) ?? default;
                        return RawFrame.Capture(window).Pixel((int)spot.X, (int)spot.Y);
                    }
                }
                finally
                {
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                    RenderHost.Pump(1);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task DisplayHeadings_AreLiveTextInTheDisplayFace_FilledOutlinedAndBuiltOnce()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                var heading = new HeadingText { Text = "Baffleword", Classes = { "h1" }, FontSize = 56, Margin = new Thickness(20) };
                Window window = RenderHost.Show(new Border { Child = heading }, ThemeVariant.Dark, 520, 160);
                try
                {
                    RenderHost.Pump(4);
                    RawFrame pixels = RawFrame.Capture(window);
                    Color outline = RenderHost.Colors(heading.Outline!).Single();
                    IReadOnlyList<Color> fill = RenderHost.Colors(heading.Fill!);
                    int outlinePixels = 0;
                    int fillPixels = 0;
                    Point origin = heading.TranslatePoint(default, window) ?? default;
                    for (int y = (int)origin.Y; y < (int)(origin.Y + heading.Bounds.Height); y++)
                    {
                        for (int x = (int)origin.X; x < (int)(origin.X + heading.Bounds.Width); x++)
                        {
                            Color shown = pixels.Pixel(x, y);
                            outlinePixels += Distance(shown, outline) < 30 ? 1 : 0;
                            fillPixels += DistanceToGradient(shown, fill[0], fill[^1]) < 20 ? 1 : 0;
                        }
                    }

                    if (outlinePixels < 300 || fillPixels < 300)
                    {
                        problems.Add($"the heading shows its outline ({outlinePixels} px) and its gold fill ({fillPixels} px)");
                    }

                    if (TypefaceOf(heading) != "Lilita One")
                    {
                        problems.Add($"the heading renders in {TypefaceOf(heading)}, not the bundled display face");
                    }

                    int builds = heading.GlyphBuilds;
                    heading.InvalidateVisual();
                    RenderHost.Pump(3);
                    if (heading.GlyphBuilds != builds || builds == 0)
                    {
                        problems.Add($"the heading's outline geometry is built once and reused by later frames ({builds} then {heading.GlyphBuilds})");
                    }

                    heading.Text = "Settings";
                    RenderHost.Pump(3);
                    if (heading.GlyphBuilds != builds + 1)
                    {
                        problems.Add("new text builds the geometry again");
                    }

                    RenderHost.SaveCapture(window, "dark-heading-text.png");
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task EveryText_OnEveryScreen_RendersInABundledFace()
    {
        // Weights of a bundled family register under names of their own, such as "Inter SemiBold".
        string[] bundled = ["Nunito", "Lilita One", "Fira Mono"];
        HashSet<string> seen = [];
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ScreenSpec screen in Screens.All)
                {
                    ThemeRenderTests.RenderScreen(screen, ThemeVariant.Light, window =>
                    {
                        foreach (TextBlock text in RenderHost.FindAll<TextBlock>(window, t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)))
                        {
                            string face = TypefaceOf(text);
                            string? family = bundled.FirstOrDefault(name => face == name || face.StartsWith(name + " ", StringComparison.Ordinal));
                            if (family is null)
                            {
                                problems.Add($"{screen.Id}: '{text.Text}' renders in {face}");
                            }
                            else
                            {
                                seen.Add(family);
                            }
                        }
                    });
                }

                RenderLogSink.Instance.Drain();
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty("text renders the same on Windows, macOS and Linux only in the game's own fonts");
        seen.Should().BeEquivalentTo(bundled, "control: body text, headings and the board code each use their face");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheAboutScreen_CreditsTheBundledFaces_AndTheWorldAndScapeArt()
    {
        List<string> credits = await RenderHost.Session.Dispatch(
            () =>
            {
                ViewModels.AboutViewModel about = Screens.About();
                return about.CreditGroups.SelectMany(group => group.Entries.Select(entry => $"{group.Category}|{entry.Title}|{entry.Entry.License}")).ToList();
            },
            TestContext.Current.CancellationToken);

        credits.Should().Contain(line => line.StartsWith("Font|Lilita One", StringComparison.Ordinal) && line.EndsWith("|SIL Open Font License 1.1", StringComparison.Ordinal))
            .And.Contain(line => line.StartsWith("Font|Fira Mono", StringComparison.Ordinal) && line.EndsWith("|SIL Open Font License 1.1", StringComparison.Ordinal))
            .And.Contain(line => line.StartsWith("Font|Nunito", StringComparison.Ordinal))
            .And.Contain(line => line.StartsWith("Font|Inter", StringComparison.Ordinal))
            .And.Contain(line => line.StartsWith("Art|Arcade worlds and scapes", StringComparison.Ordinal))
            .And.NotContain(line => line.Contains("Placeholder", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gets the family of the face a text renders in.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The family name, or "(none)".</returns>
    internal static string TypefaceOf(TextBlock text) =>
        FontManager.Current.TryGetGlyphTypeface(new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), out GlyphTypeface? face)
            ? face.FamilyName
            : "(none)";

    private static Color ToColor(SKColor color) => Color.FromRgb(color.Red, color.Green, color.Blue);

    private static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    // How far a color is from the straight line between two gradient stops (Euclidean, in 0-255 units).
    private static double DistanceToGradient(Color shown, Color from, Color to)
    {
        double dr = to.R - from.R;
        double dg = to.G - from.G;
        double db = to.B - from.B;
        double length = (dr * dr) + (dg * dg) + (db * db);
        double t = length < 1 ? 0 : Math.Clamp((((shown.R - from.R) * dr) + ((shown.G - from.G) * dg) + ((shown.B - from.B) * db)) / length, 0, 1);
        double r = shown.R - (from.R + (t * dr));
        double g = shown.G - (from.G + (t * dg));
        double b = shown.B - (from.B + (t * db));
        return Math.Sqrt((r * r) + (g * g) + (b * b));
    }

    private static bool Near(Color shown, SKColor expected) =>
        Math.Abs(shown.R - expected.Red) + Math.Abs(shown.G - expected.Green) + Math.Abs(shown.B - expected.Blue) < 40;

    private static bool TitleLinkRingVisible(Window window, Button button)
    {
        Border border = RenderHost.Find<Border>(button, element => element.Name == "LinkSurface");
        Point middle = border.TranslatePoint(new Point(1, border.Bounds.Height / 2), window)!.Value;
        Color pixel = RawFrame.Capture(window).Pixel((int)middle.X, (int)middle.Y);
        Color expected = Color.FromRgb(255, 217, 121);
        return Math.Abs(pixel.R - expected.R) + Math.Abs(pixel.G - expected.G) + Math.Abs(pixel.B - expected.B) < 45;
    }

    private static NineSliceFrame Frame(Button button) => RenderHost.Find<NineSliceFrame>(button, f => f.Name == "ButtonBorder");

    private static Point Centre(Window window, Control control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window) ?? default;

    private static Color Centre(NineSliceFrame frame)
    {
        Window window = (Window)TopLevel.GetTopLevel(frame)!;
        Point centre = Centre(window, frame);
        return RawFrame.Capture(window).Pixel((int)centre.X, (int)centre.Y - 8);
    }

    // 64 x 64 px of 2x art, cut 16 px in: four colored corners, colored edges and a white center; with the padding
    // its rim needs, if any, and its narrow padding (the same unless given).
    private static FrameSkin QuadrantSkin(Thickness padding = default, Thickness? narrow = null)
    {
        using var art = new SKBitmap(64, 64, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                bool left = x < 16;
                bool right = x >= 48;
                bool top = y < 16;
                bool bottom = y >= 48;
                SKColor color = (left, right, top, bottom) switch
                {
                    (true, _, true, _) => _topLeft,
                    (_, true, true, _) => _topRight,
                    (true, _, _, true) => _bottomLeft,
                    (_, true, _, true) => _bottomRight,
                    _ when left || right || top || bottom => _edge,
                    _ => _centre,
                };
                art.SetPixel(x, y, color);
            }
        }

        using SKData png = art.Encode(SKEncodedImageFormat.Png, 100);
        using Stream stream = png.AsStream();
        var bitmap = new Bitmap(stream);
        return new FrameSkin(LookFrameSlot.Card, new Dictionary<FrameArt, IImage> { [FrameArt.Normal] = bitmap }, new PixelSize(64, 64), new Thickness(16), new LookFramePadding(padding, narrow ?? padding), 2, FrameFill.Stretch, FrameFill.Stretch);
    }

    // A 1536 x 1024 master: red bands 70 px deep at the top and bottom, green bands 75 px wide at the sides, white (or
    // the given fill) inside; with a depth map that is near on its left half.
    private static SceneAsset BandedScene(bool withDepth = false, string? ambient = null, SKColor? fill = null)
    {
        using var master = new SKBitmap(1536, 1024, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(master))
        {
            canvas.Clear(fill ?? _centre);
            using var red = new SKPaint { Color = _topLeft };
            using var green = new SKPaint { Color = _topRight };
            canvas.DrawRect(0, 0, 1536, 70, red);
            canvas.DrawRect(0, 1024 - 70, 1536, 70, red);
            canvas.DrawRect(0, 0, 75, 1024, green);
            canvas.DrawRect(1536 - 75, 0, 75, 1024, green);
        }

        byte[] scene = Png(master);
        byte[]? depth = null;
        if (withDepth)
        {
            using var map = new SKBitmap(768, 512, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(map))
            {
                canvas.Clear(new SKColor(128, 128, 128));
                using var near = new SKPaint { Color = SKColors.White };
                canvas.DrawRect(0, 0, 384, 512, near);
            }

            depth = Png(map);
        }

        var layout = new SceneLayout(SceneLayout.Default.SafeArea, 0.74f, 0.86f, Parallax: 0.01f, DepthOfField: 0f, Vignette: 0f);
        return new SceneAsset("test/banded", () => SceneTextures.Decode(scene, depth), layout, SKColors.Transparent, ambient);

        static byte[] Png(SKBitmap bitmap)
        {
            using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
    }

    private readonly record struct SceneRun(bool Drifted, int Particles, FxQuality? Quality);
}
