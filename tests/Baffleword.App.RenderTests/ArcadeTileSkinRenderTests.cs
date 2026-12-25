// <copyright file="ArcadeTileSkinRenderTests.cs" company="Randy Northrup">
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
using Baffleword.Fx.Avalonia;
using SkiaSharp;
using Xunit;
using Ellipse = Avalonia.Controls.Shapes.Ellipse;

/// <summary>
/// On screen: in each world look that brings the tiles (Verdant Meadow and Glacier Peaks), in both
/// themes, every hazard skin (ice at each of its layers, a vine) draws over its tile's face and under its letter, and
/// every bonus badge (a Clock, a Gem, a Coin) at its corner, over the widest letters (W, M, Qu), with the letter still
/// readable: at least 97% of its pixels unchanged and 3:1 against what surrounds it (the letter readability test). Under
/// reduced motion the skins and badges hold still (the vine's grow-in, a one-shot, crossfades to its last frame);
/// otherwise the badges' loops play. In Ember Caldera's and Storm Coast's looks, both themes,
/// The skins (a bomb's fuse, with and without its last seconds' urgent tint, lava, a burning tile, Ash, a
/// charged lightning tile, the Fire Opal and the Pearl) draw under their letters, which stay readable the same way.
/// On screen: in the same two looks, both themes, the tricks (a Locked tile's dark chains with their
/// light rim, a Spinner's ring, a Fading tile faded to "?") show round their letters, which stay readable the same way.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ArcadeTileSkinRenderTests
{
    // Three frozen tiles (their layers set to 3, 2 and 1 below), a vine and one of each bonus tile (given W, M and Qu).
    private const string SkinSpawns = """
        [{ "modifier": "frozen", "chance": 1.0, "maximum": 3, "charges": 3 }, { "modifier": "vine", "chance": 1.0, "maximum": 1 },
         { "modifier": "clock", "chance": 1.0, "maximum": 1 }, { "modifier": "gem", "chance": 1.0, "maximum": 1 }, { "modifier": "coin", "chance": 1.0, "maximum": 1 }]
        """;

    // One of each of the skinned tiles, and a second bomb (its fuse set short below, so its urgent tint shows).
    private const string WeatherSpawns = """
        [{ "modifier": "bomb", "chance": 1.0, "maximum": 2 }, { "modifier": "lava", "chance": 1.0, "maximum": 1 },
         { "modifier": "burning", "chance": 1.0, "maximum": 1 }, { "modifier": "ash", "chance": 1.0, "maximum": 1 },
         { "modifier": "lightning", "chance": 1.0, "maximum": 1 }, { "modifier": "opal", "chance": 1.0, "maximum": 1 },
         { "modifier": "pearl", "chance": 1.0, "maximum": 1 }]
        """;

    // Two Locked tiles, a Spinner and a Fading tile (faded below).
    private const string TrickSpawns = """
        [{ "modifier": "locked", "chance": 1.0, "maximum": 2 }, { "modifier": "spinner", "chance": 1.0, "maximum": 1 },
         { "modifier": "fading", "chance": 1.0, "maximum": 1 }]
        """;

    private static readonly string[] _tricks = [LockedModifier.ModifierId, SpinnerModifier.ModifierId, FadingModifier.ModifierId];

    private static readonly string[] _skinned = [FrozenModifier.ModifierId, VineModifier.ModifierId, ClockModifier.ModifierId, GemModifier.ModifierId, CoinModifier.ModifierId];

    private static readonly string[] _weatherSkinned =
    [
        BombModifier.ModifierId, LavaModifier.ModifierId, BurningModifier.ModifierId, AshModifier.ModifierId, LightningModifier.ModifierId,
        FireOpalModifier.ModifierId, PearlModifier.ModifierId,
    ];

    public static TheoryData<string, string> LooksAndThemes { get; } = new()
    {
        { "verdant-meadow", "light" },
        { "verdant-meadow", "dark" },
        { "glacier-peaks", "light" },
        { "glacier-peaks", "dark" },
    };

    public static TheoryData<string, string> WeatherLooksAndThemes { get; } = new()
    {
        { "ember-caldera", "light" },
        { "ember-caldera", "dark" },
        { "storm-coast", "light" },
        { "storm-coast", "dark" },
    };

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(LooksAndThemes))]
    public Task EveryTilesSkinOrBadge_Draws_AndItsLetterStaysReadable(string lookId, string themeName) =>
        JudgeSkinsAsync(lookId, themeName, SkinSpawns, _skinned, 7, SetStates, "skins", TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(WeatherLooksAndThemes))]
    public Task IncrementBsSkins_DrawUnderTheirLetters_WhichStayReadable(string lookId, string themeName) =>
        JudgeSkinsAsync(lookId, themeName, WeatherSpawns, _weatherSkinned, 8, SetFuseShort, "weather-skins", TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(WeatherLooksAndThemes))]
    public Task IncrementCsTricks_ShowRoundTheirLetters_WhichStayReadable(string lookId, string themeName) =>
        JudgeSkinsAsync(lookId, themeName, TrickSpawns, _tricks, 4, SetFaded, "trick-skins", TestContext.Current.CancellationToken);

    [Theory(Timeout = 60_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheBadgesLoopsPlay_AndUnderReducedMotion_EverySkinAndBadgeHoldsStill(bool reducedMotion)
    {
        List<(string Sheet, int? Before, int? After)> frames = await RenderHost.Session.Dispatch(
            () =>
            {
                var clock = new SteppedClock();
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(SkinSpawns));
                stage.Effects.SetReducedMotion(reducedMotion);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    List<(ArcadeSheetView Sheet, int? Frame)> before = [
                        .. RenderHost.FindAll<ArcadeSheetView>(view, sheet => sheet.IsEffectivelyVisible && sheet.Name is null)
                            .Select(sheet => (sheet, Player(sheet).Diagnostics.LastFrame))
                    ];
                    for (int i = 0; i < 9; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(40));
                        RenderHost.Pump(1);
                    }

                    return before.Select(entry => (entry.Sheet.Sheet?.Manifest.Name ?? "none", entry.Frame, Player(entry.Sheet).Diagnostics.LastFrame)).ToList();
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        frames.Should().HaveCount(7, "three ice skins, a vine and three badges show");
        frames.Should().AllSatisfy(frame => frame.Before.Should().NotBeNull($"{frame.Sheet} drew a frame"));
        if (reducedMotion)
        {
            // The loops and still skins hold one frame; the vine's grow-in, a one-shot, crossfades to its last frame.
            frames.Where(frame => frame.Sheet != "vine_overgrow").Should().AllSatisfy(frame => frame.After.Should().Be(frame.Before, $"{frame.Sheet} holds still under reduced motion"));
            frames.Single(frame => frame.Sheet == "vine_overgrow").After.Should().Be(15, "the vine's grow-in crossfades to its last frame, with no motion between");
        }
        else
        {
            frames.Where(frame => frame.Sheet is "clock_tick_loop" or "coin_spin_loop")
                .Should().HaveCount(2).And.AllSatisfy(frame => frame.After.Should().NotBe(frame.Before, $"{frame.Sheet} loops"));
        }
    }

    private static async Task JudgeSkinsAsync(string lookId, string themeName, string spawns, string[] skinnedIds, int count, Action<ArcadeGameViewModel> setStates, string folder, CancellationToken cancellationToken)
    {
        (List<string> problems, List<string> report) = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                List<string> lines = [];
                HeadlessTestApp.Looks.ShowLook(lookId);
                var clock = new SteppedClock();
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(spawns));
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                FxLayer.SetTimeProvider(view, clock);
                ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                Window window = RenderHost.Show(view, theme, 1280, 800);
                try
                {
                    setStates(game);
                    RenderHost.Pump(4);

                    // The vines grow in and the one-shot skins reach their held last frames.
                    for (int i = 0; i < 40; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(50));
                        RenderHost.Pump(1);
                    }

                    List<ArcadeTileViewModel> skinned = [.. game.Tiles.Where(tile => !tile.IsBursting && skinnedIds.Contains(tile.ModifierId))];
                    if (skinned.Count != count)
                    {
                        found.Add(string.Create(CultureInfo.InvariantCulture, $"{skinned.Count} skinned tiles were dealt, not {count}"));
                    }

                    List<ArcadeSheetView> sheets = RenderHost.FindAll<ArcadeSheetView>(RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid"));
                    using SKBitmap shown = Capture(window);
                    RenderHost.SaveCapture(window, $"arcade/{folder}/{lookId}-{themeName}.png");
                    foreach (ArcadeSheetView sheet in sheets)
                    {
                        sheet.Opacity = 0;
                    }

                    foreach (Ellipse ring in Rings(view))
                    {
                        ring.Opacity = 0;
                    }

                    RenderHost.Pump(2);
                    using SKBitmap bare = Capture(window);
                    foreach (ArcadeTileViewModel tile in skinned)
                    {
                        Judge(view, window, tile, bare, shown, found, lines);
                    }

                    return (found.Select(problem => $"{lookId} {themeName}: {problem}").ToList(), lines);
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
            Path.Combine(Directory.CreateDirectory(Path.Combine(RenderHost.CaptureDirectory, "arcade", folder)).FullName, $"{lookId}-{themeName}.txt"),
            report,
            cancellationToken);
        problems.Should().BeEmpty();
    }

    // Sets the three frozen tiles' layers to 3, 2 and 1, so each ice stage shows, and gives the bonus tiles the widest
    // letters, which reach furthest towards a corner badge.
    private static void SetStates(ArcadeGameViewModel game)
    {
        ArcadeTileViewModel[] ice = [.. game.Tiles.Where(tile => tile.ModifierId == FrozenModifier.ModifierId).OrderBy(tile => tile.Row).ThenBy(tile => tile.Column)];
        for (int i = 0; i < ice.Length; i++)
        {
            Restate(game, ice[i], tile => tile with { ModifierState = new ModifierState(3 - i, TimeSpan.Zero) });
        }

        string[] widest = ["W", "M", "Qu"];
        ArcadeTileViewModel[] bonus = [.. game.Tiles.Where(tile => tile.Badge is not null).OrderBy(tile => tile.Row).ThenBy(tile => tile.Column)];
        for (int i = 0; i < bonus.Length; i++)
        {
            string face = widest[i % widest.Length];
            Restate(game, bonus[i], tile => tile with { Face = face });
        }
    }

    // Sets the second bomb's fuse into its last seconds: its sheet plays faster and the tile takes its urgent tint.
    private static void SetFuseShort(ArcadeGameViewModel game)
    {
        ArcadeTileViewModel bomb = game.Tiles.Where(tile => tile.ModifierId == BombModifier.ModifierId).OrderBy(tile => tile.Row).ThenBy(tile => tile.Column).Last();
        Restate(game, bomb, tile => tile with { ModifierState = new ModifierState(0, TimeSpan.FromSeconds(8)) });
    }

    // Fades the Fading tile's letter to "?": its time on the board passes the fade time.
    private static void SetFaded(ArcadeGameViewModel game)
    {
        ArcadeTileViewModel fading = game.Tiles.Single(tile => tile.ModifierId == FadingModifier.ModifierId);
        TimeSpan faded = fading.Tuning.FadeTime + TimeSpan.FromSeconds(1);
        Restate(game, fading, tile => tile with { ModifierState = new ModifierState(0, faded) });
    }

    private static void Restate(ArcadeGameViewModel game, ArcadeTileViewModel view, Func<ArcadeTile, ArcadeTile> change)
    {
        var square = new TilePosition(view.Row, view.Column);
        view.Update(change(game.Session!.Board.TileAt(square)), square);
    }

    private static void Judge(ArcadeGameView view, Window window, ArcadeTileViewModel tile, SKBitmap bare, SKBitmap shown, List<string> problems, List<string> report)
    {
        var letters = RenderHost.Find<ItemsControl>(view, items => items.Name == "LetterGrid");
        Control slot = ((ContentPresenter)letters.ContainerFromItem(tile)!).Child!;
        TileGlyph glyph = RenderHost.Find<TileGlyph>(slot);
        Rect face = new Rect(slot.Bounds.Size).TransformToAABB(slot.TransformToVisual(window)!.Value);
        Color letter = ((ISolidColorBrush)glyph.Foreground!).Color;
        Color halo = (glyph.Halo as ISolidColorBrush)?.Color ?? letter;
        LetterReadability reading = Readability.Measure(bare, shown, face, letter, halo);

        // A skin draws over the face; a badge in its own box at the corner, partly past the face; a Spinner's ring round
        // its letter. A faded tile's "?" is its letter, with nothing drawn over it.
        ArcadeSheetView? sheet = RenderHost.FindAll<ArcadeSheetView>(slot, sheet => sheet.IsVisible && sheet.SheetName is not null).FirstOrDefault();
        Ellipse? ring = Rings(slot).FirstOrDefault(ring => ring.IsVisible);
        Control? mark = sheet is not null ? Player(sheet) : ring;
        Rect box = mark is null ? face : new Rect(mark.Bounds.Size).TransformToAABB(mark.TransformToVisual(window)!.Value);
        int drawn = Changed(bare, shown, box);
        string name = $"{tile.ModifierId} ({tile.HazardSkin ?? tile.Badge ?? (ring is null ? "faded" : "ring")}) {tile.Letter} at row {tile.Row + 1}, column {tile.Column + 1}";
        report.Add(string.Create(CultureInfo.InvariantCulture, $"{name} | {reading.GlyphPixels} letter pixels | {reading.KeptFraction:P1} kept | {drawn} skin pixels | {Wcag.Hex(letter)} on {Wcag.Hex(reading.Ring)} = {reading.RingContrast:F2}:1"));
        if (reading.GlyphPixels < 20)
        {
            problems.Add($"{name}: only {reading.GlyphPixels} letter pixels found without the skin");
        }

        if (reading.KeptFraction < 0.97)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: the skin covers the letter ({reading.KeptFraction:P1} of its pixels unchanged)"));
        }

        if (reading.RingContrast < Wcag.MinimumLargeTextContrast)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: the letter against its surround is {reading.RingContrast:F2}:1"));
        }

        // A ring is a thin dashed line: it changes less of its box than a skin does.
        if (mark is not null && drawn < box.Width * box.Height * (ring is null ? 0.05 : 0.02))
        {
            problems.Add($"{name}: its skin or badge barely drew ({drawn} pixels changed)");
        }
    }

    private static int Changed(SKBitmap a, SKBitmap b, Rect area)
    {
        int changed = 0;
        for (int y = (int)area.Top; y < (int)area.Bottom; y++)
        {
            for (int x = (int)area.Left; x < (int)area.Right; x++)
            {
                SKColor p = a.GetPixel(x, y);
                SKColor q = b.GetPixel(x, y);
                if (Math.Max(Math.Abs(p.Red - q.Red), Math.Max(Math.Abs(p.Green - q.Green), Math.Abs(p.Blue - q.Blue))) > 30)
                {
                    changed++;
                }
            }
        }

        return changed;
    }

    private static SKBitmap Capture(Window window)
    {
        RenderHost.Pump(1);
        using Avalonia.Media.Imaging.Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return GameFxScene.Decode(frame);
    }

    private static SpriteSheetPlayer Player(ArcadeSheetView sheet) => RenderHost.Find<SpriteSheetPlayer>(sheet);

    private static List<Ellipse> Rings(Visual root) => RenderHost.FindAll<Ellipse>(root, ellipse => ellipse.Classes.Contains("spinner-ring"));
}
