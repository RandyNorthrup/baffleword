// <copyright file="WeatherRenderTests.cs" company="Randy Northrup">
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
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using SkiaSharp;
using Xunit;

/// <summary>
/// On screen: with each weather event playing (Golden Hour, a Blizzard, an Eruption, a Thunderstorm, a Wind
/// Gust, a Flood), in Ember Caldera's and Storm Coast's looks, both themes, at 800 x 600 and 1280 x 800 (the Small trait),
/// 1920 x 1080 (Large) and the 3840 x 2160 layout (FourK): the HUD's text, the weather's banner included, passes the
/// readability gates (4.5:1 and 14 px), the game's key parts stay whole on screen, and every board letter stays
/// readable through the weather (its sky, particles, bands, water and marks): at least 97% of its pixels unchanged and
/// 3:1 against what surrounds it. Under reduced motion the banner and the sky stay, no particles fall and the bands
/// hold still. The busiest board (a flood's rain and water, six animated skins, a bomb chain going off) draws its effects
/// and skins within the frame budget at 1280 x 800 at High, and allocates nothing doing it.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class WeatherRenderTests
{
    // Five of B's tiles on the board, each event in turn, and the moments each is judged at: as it plays.
    private const string Spawns = """
        [{ "modifier": "bomb", "chance": 1.0, "maximum": 1 }, { "modifier": "lava", "chance": 1.0, "maximum": 1 },
         { "modifier": "lightning", "chance": 1.0, "maximum": 1 }, { "modifier": "opal", "chance": 1.0, "maximum": 1 },
         { "modifier": "pearl", "chance": 1.0, "maximum": 1 }]
        """;

    private const string Schedule = """
        [{ "event": "golden-hour", "at": 2 }, { "event": "blizzard", "at": 14 }, { "event": "eruption", "at": 28 },
         { "event": "thunderstorm", "at": 34 }, { "event": "wind-gust", "at": 42 }, { "event": "flood", "at": 45 }]
        """;

    // Each event a second after it starts, its banner still up; then the flood late on, the board carrying every event's
    // marks (frost, lava, lightning, two rows of water) and the banner gone.
    private static readonly (WeatherKind Kind, double At, bool Banner)[] _moments =
    [
        (WeatherKind.GoldenHour, 3, true), (WeatherKind.Blizzard, 15, true), (WeatherKind.Eruption, 29, true), (WeatherKind.Thunderstorm, 35, true),
        (WeatherKind.WindGust, 42.5, true), (WeatherKind.Flood, 46, true), (WeatherKind.Flood, 58, false),
    ];

    private static readonly string[] _looks = ["ember-caldera", "storm-coast"];
    private static readonly string[] _themes = ["light", "dark"];

    public static TheoryData<string, string, int, int> AtTheSmallSizes => Cases((800, 600), (1280, 800));

    public static TheoryData<string, string, int, int> AtFullHd => Cases((1920, 1080));

    public static TheoryData<string, string, int, int> AtFourK => Cases((3840, 2160));

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(AtTheSmallSizes))]
    public Task EachWeather_KeepsTheBoardsLettersAndTheHudsText_Readable_AtTheSmallSizes(string lookId, string themeName, int width, int height) =>
        JudgeAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 900_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(AtFullHd))]
    public Task EachWeather_KeepsTheBoardsLettersAndTheHudsText_Readable_AtFullHd(string lookId, string themeName, int width, int height) =>
        JudgeAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 1_800_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(AtFourK))]
    public Task EachWeather_KeepsTheBoardsLettersAndTheHudsText_Readable_AtFourK(string lookId, string themeName, int width, int height) =>
        JudgeAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Fact(Timeout = 120_000)]
    public async Task UnderReducedMotion_TheBannerAndSkyStay_NoParticlesFall_AndTheBandsHoldStill()
    {
        (bool Banner, double Sky, int Particles, int? CloudsBefore, int? CloudsAfter) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns("[]", """[{ "event": "thunderstorm", "at": 2 }]"""));
                stage.Effects.SetReducedMotion(true);
                stage.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(true);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    stage.PlayFor(game, TimeSpan.FromSeconds(2.5));
                    Step(clock, 6);
                    SpriteSheetPlayer clouds = RenderHost.Find<SpriteSheetPlayer>(RenderHost.Find<ArcadeSheetView>(view, sheet => sheet.Name == "StormClouds"));
                    int? before = clouds.Diagnostics.LastFrame;
                    Step(clock, 12);
                    FxLayer underlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "UnderlayFx");
                    Border sky = RenderHost.Find<Border>(view, border => border.Name == "WeatherSky");
                    return (game.Weather.IsBannerShowing, sky.Opacity, underlay.Diagnostics.ParticleCount, before, clouds.Diagnostics.LastFrame);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        seen.Banner.Should().BeTrue("the banner stays under reduced motion");
        seen.Sky.Should().Be(1, "the sky shows its tint at once, without fading");
        seen.Particles.Should().Be(0, "no rain falls under reduced motion");
        seen.CloudsBefore.Should().NotBeNull();
        seen.CloudsAfter.Should().Be(seen.CloudsBefore, "the storm's clouds hold still");
    }

    [Fact(Timeout = 180_000)]
    public async Task TheBusiestBoard_DrawsItsEffectsAndSkins_WithinTheFrameBudget_AtHigh_AndAllocatesNothing()
    {
        // The software renderer at 1280 x 800, High: a Flood's rain and water, six animated skins and badges (lava, two
        // Fire Opals, two Pearls and a Clock) and a chain of three bombs going off with their blasts. The median frame is judged, as the scene's budget is, so a collection or a busy neighbor can't
        // fail the run. On a shared CI runner the time is only reported (FrameBudget); the
        // controls and the zero-allocation checks hold everywhere.
        const double Budget = 8;
        const string Busiest = """
            [{ "modifier": "bomb", "chance": 1.0, "maximum": 3 }, { "modifier": "lava", "chance": 1.0, "maximum": 1 },
             { "modifier": "opal", "chance": 1.0, "maximum": 2 }, { "modifier": "pearl", "chance": 1.0, "maximum": 2 },
             { "modifier": "clock", "chance": 1.0, "maximum": 1 }]
            """;
        (double Effects, long EffectsBytes, double Skins, long SkinBytes, int Particles, int Sprites, int SkinCount) measured = await RenderHost.Session.Dispatch(
            () =>
            {
                // The flood rains from 5 s; the bombs go off at 10 s.
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(Busiest, """[{ "event": "flood", "at": 5 }]"""));
                stage.Effects.SetQuality(FxQualityMode.High);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    stage.PlayFor(game, TimeSpan.FromSeconds(10.25));
                    FxLayer overlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "ArcadeOverlayFx");
                    FxLayer underlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "UnderlayFx");
                    List<SpriteSheetPlayer> skins = [
                        .. RenderHost.FindAll<ArcadeSheetView>(RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid"), sheet => sheet.IsEffectivelyVisible && sheet.SheetName is not null)
                            .Select(sheet => RenderHost.Find<SpriteSheetPlayer>(sheet))
                    ];
                    Step(clock, 8);
                    overlay.Diagnostics.Frames.Reset();
                    underlay.Diagnostics.Frames.Reset();
                    skins.ForEach(skin => skin.Diagnostics.Frames.Reset());
                    for (int frame = 0; frame < 30; frame++)
                    {
                        Step(clock, 1);
                    }

                    double effects = Median(overlay.Diagnostics.Frames.Milliseconds()) + Median(underlay.Diagnostics.Frames.Milliseconds());
                    long effectsBytes = Median(overlay.Diagnostics.Frames.Allocations()) + Median(underlay.Diagnostics.Frames.Allocations());
                    double skinsMedian = skins.Sum(skin => Median(skin.Diagnostics.Frames.Milliseconds()));
                    long skinBytes = skins.Sum(skin => Median(skin.Diagnostics.Frames.Allocations()));
                    return (effects, effectsBytes, skinsMedian, skinBytes, underlay.Diagnostics.ParticleCount, overlay.Diagnostics.SpriteCount, skins.Count);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        string report = string.Create(
            CultureInfo.InvariantCulture,
            $"Busiest board at 1280 x 800, High, software renderer: effects {measured.Effects:F2} ms median ({measured.Particles} particles, {measured.Sprites} sheets), {measured.SkinCount} skins {measured.Skins:F2} ms median together; budget {Budget} ms ({FrameBudget.Where(FrameBudget.OnSharedRunner)}); median allocation {measured.EffectsBytes} bytes (effects), {measured.SkinBytes} bytes (skins) per frame.\n");
        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "busiest-board-frame-budget.txt"), report, TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report);
        measured.Particles.Should().BeGreaterThan(0, "control: the flood's rain falls");
        measured.SkinCount.Should().BeGreaterThanOrEqualTo(6, "control: six animated skins and badges draw");
        FrameBudget.Check(measured.Effects + measured.Skins, Budget, "the busiest board's effects and skins take under half of a 60 fps frame");
        measured.EffectsBytes.Should().Be(0, "a frame of the effects allocates nothing");
        measured.SkinBytes.Should().Be(0, "a frame of the skins allocates nothing");
    }

    [Fact(Timeout = 180_000)]
    public async Task AStormMidStrike_DrawsWithinTheFrameBudget_AtHigh_AndAllocatesNothing()
    {
        // Increment C closes B's gap: a Thunderstorm's frames as a strike lands. Its rain under the letters, its clouds
        // above the board, the strike's sheet over its tile, and the board's animated skins (two charged lightning tiles,
        // two Fire Opals, two Pearls), timed together from their own frame samples while the strike plays. The median
        // frame is judged against the busiest board's budget, and only reported on a shared CI runner (FrameBudget).
        const double Budget = 8;
        const string Stormy = """
            [{ "modifier": "lightning", "chance": 1.0, "maximum": 2 }, { "modifier": "opal", "chance": 1.0, "maximum": 2 },
             { "modifier": "pearl", "chance": 1.0, "maximum": 2 }]
            """;
        (double Effects, long EffectsBytes, double Players, long PlayerBytes, int Particles, int Strikes, int PlayerCount, string Each) measured = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(Stormy, """[{ "event": "thunderstorm", "at": 2 }]"""));
                stage.Effects.SetQuality(FxQualityMode.High);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    stage.PlayFor(game, TimeSpan.FromSeconds(2.5));
                    Step(clock, 30);
                    FxLayer overlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "ArcadeOverlayFx");
                    FxLayer underlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "UnderlayFx");

                    // Play on until a strike's sheet is over the board, then a few frames into it.
                    for (int tick = 0; tick < 120 && overlay.Diagnostics.SpriteCount == 0; tick++)
                    {
                        stage.PlayFor(game, TimeSpan.FromMilliseconds(50));
                        Step(clock, 1);
                    }

                    int strikes = overlay.Diagnostics.SpriteCount;
                    List<SpriteSheetPlayer> players =
                    [
                        .. RenderHost.FindAll<ArcadeSheetView>(view, sheet => sheet.IsEffectivelyVisible && sheet.SheetName is not null)
                            .Select(sheet => RenderHost.Find<SpriteSheetPlayer>(sheet)),
                    ];
                    overlay.Diagnostics.Frames.Reset();
                    underlay.Diagnostics.Frames.Reset();
                    players.ForEach(player => player.Diagnostics.Frames.Reset());
                    for (int frame = 0; frame < 20; frame++)
                    {
                        Step(clock, 1);
                    }

                    double effects = Median(overlay.Diagnostics.Frames.Milliseconds()) + Median(underlay.Diagnostics.Frames.Milliseconds());
                    long effectsBytes = Median(overlay.Diagnostics.Frames.Allocations()) + Median(underlay.Diagnostics.Frames.Allocations());
                    double playersMedian = players.Sum(player => Median(player.Diagnostics.Frames.Milliseconds()));
                    long playerBytes = players.Sum(player => Median(player.Diagnostics.Frames.Allocations()));
                    string each = string.Join(", ", players.Select(player => string.Create(CultureInfo.InvariantCulture, $"{player.Sheet?.Manifest.Name} {Median(player.Diagnostics.Frames.Milliseconds()):F2}")));
                    return (effects, effectsBytes, playersMedian, playerBytes, underlay.Diagnostics.ParticleCount, strikes, players.Count, each);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        string report = string.Create(
            CultureInfo.InvariantCulture,
            $"A storm mid-strike at 1280 x 800, High, software renderer: effects {measured.Effects:F2} ms median ({measured.Particles} rain particles, {measured.Strikes} strike sheets), {measured.PlayerCount} skins and the clouds {measured.Players:F2} ms median together; budget {Budget} ms ({FrameBudget.Where(FrameBudget.OnSharedRunner)}); median allocation {measured.EffectsBytes} bytes (effects), {measured.PlayerBytes} bytes (skins and clouds) per frame; each player's median: {measured.Each} ms.\n");
        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "storm-mid-strike-frame-budget.txt"), report, TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report);
        measured.Strikes.Should().BeGreaterThan(0, "control: a strike's sheet plays over the board");
        measured.Particles.Should().BeGreaterThan(0, "control: the storm's rain falls");
        measured.PlayerCount.Should().BeGreaterThanOrEqualTo(6, "control: the clouds and the animated skins draw");
        FrameBudget.Check(measured.Effects + measured.Players, Budget, "the storm mid-strike takes under half of a 60 fps frame");
        measured.EffectsBytes.Should().Be(0, "a frame of the effects allocates nothing");
        measured.PlayerBytes.Should().Be(0, "a frame of the skins and clouds allocates nothing");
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

    private static async Task JudgeAsync(string lookId, string themeName, int width, int height, CancellationToken cancellationToken)
    {
        (List<string> problems, List<string> report) = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                List<string> lines = [];
                RenderLogSink.Instance.Drain();
                HeadlessTestApp.Looks.ShowLook(lookId);
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(Spawns, Schedule));
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var clock = new SteppedClock();
                FxLayer.SetTimeProvider(view, clock);
                ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                Window window = RenderHost.Show(view, theme, width, height);
                try
                {
                    RenderHost.Pump(4);
                    TimeSpan played = TimeSpan.Zero;
                    foreach ((WeatherKind kind, double at, bool banner) in _moments)
                    {
                        stage.PlayFor(game, TimeSpan.FromSeconds(at) - played);
                        played = TimeSpan.FromSeconds(at);

                        // The effects run on their own clock: a second and a half of it lets the one-shots played since
                        // the last moment (a lava bomb, a strike, frost, a burn to Ash) play out, as they do over any tile,
                        // leaving what the weather keeps.
                        Step(clock, 90);
                        string label = string.Create(CultureInfo.InvariantCulture, $"{lookId} {themeName} {width} x {height}, {kind} at {at} s");
                        if (!game.Session!.ActiveWeather.Contains(kind))
                        {
                            found.Add($"{label}: the event isn't playing");
                        }

                        Judge(view, window, label, banner, found, lines, Path.Combine("weather", lookId, string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"), string.Create(CultureInfo.InvariantCulture, $"{themeName}-{WeatherKinds.IdOf(kind)}-{at}s.png")));
                    }

                    found.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{lookId} {themeName} {width} x {height}: {entry}"));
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
            Path.Combine(Directory.CreateDirectory(Path.Combine(RenderHost.CaptureDirectory, "weather")).FullName, string.Create(CultureInfo.InvariantCulture, $"{lookId}-{themeName}-{width}x{height}.txt")),
            report,
            cancellationToken);
        problems.Should().BeEmpty();
    }

    // One moment's judgment: the HUD's text (the banner's, while it is up) by the readability gates and the game's parts
    // on screen, then every board letter through the weather, against a render with the weather's visuals hidden.
    private static void Judge(ArcadeGameView view, Window window, string label, bool banner, List<string> problems, List<string> report, string capture)
    {
        RawFrame shownFrame = RawFrame.Last(window);
        shownFrame.SavePng(capture);
        problems.AddRange(TextContrast.SmallText(window).Select(problem => $"{label}: {problem}"));
        problems.AddRange(LookGates.Outside(window, "18-arcade-game").Select(problem => $"{label}: {problem}"));
        List<TextContrastReading> readings = TextContrast.Measure(window, shownFrame, redraw: false);
        problems.AddRange(readings.Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
        if (banner != RenderHost.FindAll<Control>(view, control => control.Name == "WeatherBanner" && control.IsEffectivelyVisible).Count > 0)
        {
            problems.Add($"{label}: the weather's banner {(banner ? "isn't showing" : "is still up")}");
        }

        using SKBitmap shown = Capture(window);
        List<Visual> weather = WeatherVisuals(view);
        Dictionary<Visual, double> opacities = weather.ToDictionary(visual => visual, visual => visual.Opacity);
        weather.ForEach(visual => visual.Opacity = 0);
        RenderHost.Pump(2);
        using SKBitmap bare = Capture(window);

        // The letters hidden too, so a letter's pixels are those that hiding it changes, not a dark skin's beside it.
        var letters = RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid");
        List<TileGlyph> glyphs = RenderHost.FindAll<TileGlyph>(letters);
        List<IDisposable?> hidden = [.. glyphs.Select(glyph => glyph.SetValue(Visual.OpacityProperty, 0d, Avalonia.Data.BindingPriority.Animation))];
        RenderHost.Pump(2);
        using SKBitmap blank = Capture(window);
        hidden.ForEach(value => value?.Dispose());
        foreach ((Visual visual, double opacity) in opacities)
        {
            visual.Opacity = opacity;
        }

        RenderHost.Pump(1);
        var game = (ArcadeGameViewModel)view.DataContext!;
        foreach (ArcadeTileViewModel tile in game.Tiles.Where(tile => !tile.IsBursting))
        {
            Control slot = ((ContentPresenter)letters.ContainerFromItem(tile)!).Child!;
            TileGlyph glyph = RenderHost.Find<TileGlyph>(slot);

            // Both corners through the UI scale (it lays every screen out at 1/scale), so at 4K the face is the
            // tile as drawn, not a third of it.
            var face = new Rect(slot.TranslatePoint(default, window)!.Value, slot.TranslatePoint(new Point(slot.Bounds.Width, slot.Bounds.Height), window)!.Value);
            Color letter = ((ISolidColorBrush)glyph.Foreground!).Color;
            Color halo = (glyph.Halo as ISolidColorBrush)?.Color ?? letter;
            LetterReadability reading = Readability.Measure(bare, shown, face, letter, halo, blank);
            string name = $"{label}: {tile.Letter} at row {tile.Row + 1}, column {tile.Column + 1}{(tile.IsSubmerged ? " (under water)" : string.Empty)}";
            report.Add(string.Create(CultureInfo.InvariantCulture, $"{name} | {reading.GlyphPixels} letter pixels | {reading.KeptFraction:P1} kept | {Wcag.Hex(letter)} on {Wcag.Hex(reading.Ring)} = {reading.RingContrast:F2}:1"));
            if (reading.GlyphPixels < 20)
            {
                problems.Add($"{name}: only {reading.GlyphPixels} letter pixels found");
            }
            else if (reading.KeptFraction < 0.97)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: the weather covers the letter ({reading.KeptFraction:P1} of its pixels unchanged)"));
            }
            else if (reading.RingContrast < Wcag.MinimumLargeTextContrast)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: the letter against its surround is {reading.RingContrast:F2}:1"));
            }
        }
    }

    // What the weather draws: the sky, the effects layer's particles, the bands, the water and the wind's marks.
    private static List<Visual> WeatherVisuals(ArcadeGameView view) =>
    [
        RenderHost.Find<Border>(view, border => border.Name == "WeatherSky"),
        RenderHost.Find<FxLayer>(view, layer => layer.Name == "ArcadeOverlayFx"),
        RenderHost.Find<FxLayer>(view, layer => layer.Name == "UnderlayFx"),
        RenderHost.Find<ArcadeSheetView>(view, sheet => sheet.Name == "StormClouds"),
        RenderHost.Find<ArcadeSheetView>(view, sheet => sheet.Name == "WindBand"),
        .. RenderHost.FindAll<Border>(view, border => border.Classes.Contains("water") || border.Classes.Contains("wind-mark")),
    ];

    private static void Step(SteppedClock clock, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
            RenderHost.Pump(1);
        }
    }

    private static SKBitmap Capture(Window window)
    {
        RenderHost.Pump(1);
        using Avalonia.Media.Imaging.Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return GameFxScene.Decode(frame);
    }

    private static double Median(double[] samples) => samples.Length == 0 ? 0 : samples.Order().ElementAt(samples.Length / 2);

    private static long Median(long[] samples) => samples.Length == 0 ? 0 : samples.Order().ElementAt(samples.Length / 2);
}
