// <copyright file="BossStageRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Core.Results;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// On screen: each boss is whole and centered on its stage above the board, on the ground or in
/// midair, and keeps its size from act to act; in phase 2 its enraged aura glows behind every sheet but the enraged
/// one; its HP and countdown pass the readability gates in the four M7 looks, both themes, at 800 x 600, 1280 x 800,
/// 1920 x 1080 and 3840 x 2160; reduced motion holds it still; the fight in phase 2 draws within the frame budget with
/// only its pack loaded; and beating it opens the trophy screen.Stage with "&lt;boss&gt; Defeated!".
/// </summary>
public sealed class BossStageRenderTests
{
    private static readonly (string Look, string Boss)[] _looks =
        [.. ArcadeCatalog.Default.Worlds.Select(world => (world.LookId, world.Levels[^1].Boss!.Id))];

    public static TheoryData<string, string, int, int> AtTheSmallSizes => Cases((800, 600), (1280, 800));

    public static TheoryData<string, string, int, int> AtFullHd => Cases((1920, 1080));

    public static TheoryData<string, string, int, int> AtFourK => Cases((3840, 2160));

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(AtTheSmallSizes))]
    public Task TheBossesHpAndCountdown_PassTheReadabilityGates_AtTheSmallSizes(string lookId, string themeName, int width, int height) =>
        JudgeStageAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(AtFullHd))]
    public Task TheBossesHpAndCountdown_PassTheReadabilityGates_AtFullHd(string lookId, string themeName, int width, int height) =>
        JudgeStageAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 900_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(AtFourK))]
    public Task TheBossesHpAndCountdown_PassTheReadabilityGates_AtFourK(string lookId, string themeName, int width, int height) =>
        JudgeStageAsync(lookId, themeName, width, height, TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [InlineData("mole-king", false)]
    [InlineData("ice-dragon", false)]
    [InlineData("fire-dragon", false)]
    [InlineData("thunderbird", true)]
    [InlineData("alien-ufo", true)]
    [InlineData("giant-octopus", true)]
    [InlineData("glitch-virus", true)]
    public async Task EachBoss_IsWholeAndCenteredOnItsStage_StandingOnTheGroundOrHovering(string bossId, bool flies)
    {
        (double StageWidth, double StageHeight, double X, double Bottom, double Top, int Inked) placed = await RenderHost.Session.Dispatch(
            () =>
            {
                BossScreen screen = Open(bossId, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderFrame(screen.Window);
                    RenderHost.Pump(2);
                    Avalonia.Rect frame = screen.Sprite.LastPlacement!.Value.Frame;
                    RawFrame shown = RawFrame.Last(screen.Window);
                    shown.SavePng($"arcade/bosses/stage-{bossId}-dark-1280x800.png");
                    Avalonia.Rect area = new Avalonia.Rect(screen.Sprite.Bounds.Size).TransformToAABB(screen.Sprite.TransformToVisual(screen.Window)!.Value);
                    screen.Sprite.IsVisible = false;
                    RenderFrame(screen.Window);
                    int inked = shown.ChangedPixels(RawFrame.Last(screen.Window), area);
                    return (screen.Sprite.Bounds.Width, screen.Sprite.Bounds.Height, frame.Center.X, frame.Bottom, frame.Top, inked);
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        placed.X.Should().BeApproximately(placed.StageWidth / 2, 0.5, "centered on the stage");
        if (flies)
        {
            placed.Bottom.Should().BeApproximately(placed.StageHeight - placed.Top, 0.5, "a flyer hovers in the middle of the stage");
        }
        else
        {
            placed.Bottom.Should().BeApproximately(placed.StageHeight, 0.5, "the frame's bottom sits on the stage's ground line, its pivot on the ground");
        }

        placed.Top.Should().BeGreaterThanOrEqualTo(0, "the whole frame is on the stage");
        placed.Inked.Should().BeGreaterThan(500, "the boss is drawn on the stage");
    }

    [Theory(Timeout = 120_000)]
    [InlineData("alien-ufo", 800, 600)]
    [InlineData("sphinx", 800, 600)]
    [InlineData("sphinx", 1280, 800)]
    [InlineData("wizard", 1280, 800)]
    public async Task ABossKeepsItsSize_FromActToAct_AndReachesPastItsStageBehindTheRails(string bossId, int width, int height)
    {
        (double[] TileSizes, int AboveTheStage, int OnTheRails) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                BossScreen screen = Open(bossId, ThemeVariant.Dark, width, height);
                BossArt art = ((BossStageViewModel)screen.Game.BossStage!).Art;
                var clock = new SteppedClock();
                screen.Sprite.TimeProvider = clock;
                try
                {
                    List<double> sizes = [];
                    int number = 100;
                    foreach (string sheet in new[] { art.Idle, art.Telegraph, art.Attack, art.Hurt, art.Defeat, art.Enraged })
                    {
                        screen.Sprite.Act = new BossAct(BossActKind.Idle, sheet, SpriteClip.Once, ++number, 0);
                        clock.Advance(TimeSpan.FromMilliseconds(sheet == art.Enraged ? 1000 : 400));
                        RenderFrame(screen.Window);
                        sizes.Add(screen.Sprite.LastPlacement!.Value.TileSize);
                        RawFrame.Last(screen.Window).SavePng($"arcade/bosses/act-{sheet}-{width}x{height}.png");
                    }

                    // The enraged glow at its height, against the same frame without the boss.
                    RawFrame shown = RawFrame.Last(screen.Window);
                    screen.Sprite.IsVisible = false;
                    RenderFrame(screen.Window);
                    RawFrame bare = RawFrame.Last(screen.Window);
                    Rect stage = OnScreen(RenderHost.Find<ContentControl>(screen.View, control => control.Name == "BossStage"), screen.Window);
                    Rect hud = OnScreen(RenderHost.Find<Control>(screen.View, control => control.Name == "BossHud"), screen.Window);
                    return (sizes.ToArray(), shown.ChangedPixels(bare, new Rect(stage.X, 0, stage.Width, stage.Y)), shown.ChangedPixels(bare, hud.Deflate(4)));
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        seen.TileSizes.Should().OnlyContain(size => Math.Abs(size - seen.TileSizes[0]) < 0.01, "an act never makes the boss bigger or smaller");
        seen.OnTheRails.Should().Be(0, "the boss passes behind the status rail");
        if (bossId == "wizard")
        {
            seen.AboveTheStage.Should().BeGreaterThan(20, "the glow isn't cut off at the stage's edge");
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task InPhase2_TheAuraGlowsBehindTheBoss_ButNotBehindTheEnragedSheet()
    {
        (bool Enraged, bool Telegraph, int Differing) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                BossScreen screen = Open("ice-dragon", ThemeVariant.Dark, 1280, 800, hp: PhaseTwoHp("ice-dragon"));
                var boss = (BossStageViewModel)screen.Game.BossStage!;
                try
                {
                    screen.Stage.TraceFreshWord(screen.Game);
                    RenderFrame(screen.Window);
                    bool enraged = boss.Act.Kind == BossActKind.Enrage && screen.Sprite.DrewAura;
                    screen.Stage.PlayFor(screen.Game, TimeSpan.FromSeconds(8.5));
                    RenderFrame(screen.Window);
                    bool telegraph = boss.Act.Kind == BossActKind.Telegraph && screen.Sprite.DrewAura;
                    RawFrame glowing = RawFrame.Last(screen.Window);
                    glowing.SavePng("arcade/bosses/aura-ice-dragon-dark-1280x800.png");
                    screen.Sprite.ShowsAura = false;
                    RenderFrame(screen.Window);
                    Avalonia.Rect area = new Avalonia.Rect(screen.Sprite.Bounds.Size).TransformToAABB(screen.Sprite.TransformToVisual(screen.Window)!.Value);
                    return (enraged, telegraph, glowing.ChangedPixels(RawFrame.Last(screen.Window), area));
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        seen.Enraged.Should().BeFalse("the enraged sheet has its glow baked in, so the aura isn't drawn behind it");
        seen.Telegraph.Should().BeTrue("in phase 2 the aura glows behind the telegraph");
        seen.Differing.Should().BeGreaterThan(200, "the glow shows round the boss");
    }

    [Fact(Timeout = 120_000)]
    public async Task UnderReducedMotion_TheBossHoldsStill()
    {
        int[] frames = await RenderHost.Session.Dispatch<int[]>(
            () =>
            {
                BossScreen screen = Open("mole-king", ThemeVariant.Light, 1280, 800, reducedMotion: true);
                var clock = new SteppedClock();
                screen.Sprite.TimeProvider = clock;
                try
                {
                    List<int> seen = [];
                    for (int i = 0; i < 12; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(250));
                        RenderFrame(screen.Window);
                        seen.Add(screen.Sprite.LastFrame);
                    }

                    return seen.ToArray();
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        frames.Distinct().Should().ContainSingle("the idle loop holds one frame under reduced motion");
    }

    [Fact(Timeout = 180_000)]
    public async Task TheFightInPhase2_DrawsWithinTheFrameBudget_AtHigh_WithOnlyItsPackLoaded_AndAllocatesNothing()
    {
        const double Budget = 8;
        (double Milliseconds, long Bytes, string[] Packs, bool Aura) measured = await RenderHost.Session.Dispatch(
            () =>
            {
                BossScreen screen = Open("thunderbird", ThemeVariant.Dark, 1280, 800, hp: PhaseTwoHp("thunderbird"));
                var clock = new SteppedClock();
                screen.Sprite.TimeProvider = clock;
                try
                {
                    screen.Stage.TraceFreshWord(screen.Game);
                    screen.Stage.PlayFor(screen.Game, TimeSpan.FromSeconds(8.5));
                    for (int i = 0; i < 10; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
                        RenderFrame(screen.Window);
                    }

                    screen.Sprite.Frames.Reset();
                    for (int i = 0; i < 30; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
                        RenderFrame(screen.Window);
                    }

                    string[] loaded = [.. ArcadeStage.Sprites.LoadedNames().Where(name => ArcadeStage.Sprites.TryGet(name, out _))];
                    string[] packs = [.. ArcadeStage.Sprites.PacksFor(loaded)];
                    return (Median(screen.Sprite.Frames.Milliseconds()), Median(screen.Sprite.Frames.Allocations()), packs, screen.Sprite.DrewAura);
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        string report = string.Create(CultureInfo.InvariantCulture, $"The Thunderbird in phase 2 (its telegraph, the aura behind it) at 1280 x 800, High, software renderer: {measured.Milliseconds:F2} ms median; budget {Budget} ms ({FrameBudget.Where(FrameBudget.OnSharedRunner)}); median allocation {measured.Bytes} bytes per frame; packs loaded: {string.Join(", ", measured.Packs)}.\n");
        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "boss-phase2-frame-budget.txt"), report, TestContext.Current.CancellationToken);
        measured.Aura.Should().BeTrue("control: phase 2's aura is drawn");
        measured.Packs.Where(pack => pack.StartsWith("boss-", StringComparison.Ordinal)).Should().Equal(["boss-thunderbird"], "only the current boss's pack is loaded");
        measured.Bytes.Should().Be(0, "a steady frame allocates nothing");
        FrameBudget.Check(measured.Milliseconds, Budget, "the boss in phase 2 takes under half of a 60 fps frame");
    }

    [Fact(Timeout = 120_000)]
    public async Task BeatingTheBoss_OpensTheTrophyStage_WithTheBossDefeated()
    {
        (bool Trophy, string? Heading, TrophyMoment? Moment) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                BossScreen screen = Open("mole-king", ThemeVariant.Dark, 1280, 800, hp: 1);
                try
                {
                    screen.Stage.TraceFreshWord(screen.Game);
                    screen.Stage.PlayFor(screen.Game, TimeSpan.FromSeconds(0.5));
                    RenderHost.Pump(6);
                    RenderHost.SaveCapture(screen.Window, "arcade/bosses/trophy-mole-king-dark-1280x800.png");
                    return (
                        RenderHost.Find<Grid>(screen.Window, g => g.Name == "TrophyOverlay").IsEffectivelyVisible,
                        RenderHost.Find<TextBlock>(screen.Window, t => t.Name == "HeadingLine").Text,
                        screen.Game.Trophy);
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((true, "Mole King Defeated!", new TrophyMoment(TrophyMomentKind.BossDefeated, "Mole King Defeated!")));
    }

    // The screen.Stage catalog with the meadow's one level a boss level, the boss's numbers the shipped catalog's.
    internal static ArcadeCatalog WithBoss(string bossId, int? hp = null)
    {
        using Stream source = typeof(ArcadeCatalog).Assembly.GetManifestResourceStream(ArcadeCatalog.ResourceName)!;
        var shipped = System.Text.Json.Nodes.JsonNode.Parse(source)!;
        var boss = shipped["bosses"]!.AsArray().Single(b => (string?)b!["id"] == bossId)!.DeepClone();
        var world = shipped["worlds"]!.AsArray().Single(w => (string?)w!["id"] == (string?)boss["world"])!;
        var fixture = System.Text.Json.Nodes.JsonNode.Parse(ArcadeStage.StageCatalog)!;
        var stage = fixture["worlds"]![0]!.DeepClone();
        fixture["worlds"] = new System.Text.Json.Nodes.JsonArray(stage);
        stage["name"] = (string?)world["name"];
        stage["lookId"] = (string?)world["lookId"];
        boss["world"] = (string?)stage["id"];
        if (hp.HasValue)
        {
            boss["hp"] = hp.Value;
        }

        var level = world["levels"]!.AsArray()[^1]!.DeepClone();
        level["number"] = 1;
        level["spawns"] = new System.Text.Json.Nodes.JsonArray();
        level["minimumWords"] = 0;
        stage["levels"] = new System.Text.Json.Nodes.JsonArray(level);
        fixture["bosses"] = new System.Text.Json.Nodes.JsonArray(boss);
        return ArcadeCatalog.Parse(fixture.ToJsonString(), ModifierCatalog.Default);
    }

    private static TheoryData<string, string, int, int> Cases(params (int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, string, int, int>();
        foreach ((string look, string _) in _looks)
        {
            foreach (string theme in new[] { "light", "dark" })
            {
                foreach ((int width, int height) in sizes)
                {
                    data.Add(look, theme, width, height);
                }
            }
        }

        return data;
    }

    private static async Task JudgeStageAsync(string lookId, string themeName, int width, int height, CancellationToken cancellationToken)
    {
        string bossId = _looks.Single(pair => pair.Look == lookId).Boss;
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                RenderLogSink.Instance.Drain();
                HeadlessTestApp.Looks.ShowLook(lookId);
                ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                BossScreen screen = Open(bossId, theme, width, height);
                string label = string.Create(CultureInfo.InvariantCulture, $"{lookId} {themeName} {width} x {height}");
                try
                {
                    screen.Stage.PlayFor(screen.Game, screen.Game.Session!.Boss!.CurrentPhase.Countdown + TimeSpan.FromSeconds(0.5));
                    RenderFrame(screen.Window);
                    RenderHost.Pump(2);
                    RawFrame frame = RawFrame.Last(screen.Window);
                    frame.SavePng($"arcade/bosses/hud-{lookId}-{themeName}-{width}x{height}.png");
                    Control hud = RenderHost.Find<Control>(screen.View, control => control.Name == "BossHud");
                    if (!hud.IsEffectivelyVisible || ((BossStageViewModel)screen.Game.BossStage!).CountdownText != "Attack!")
                    {
                        found.Add($"{label}: the boss's HUD isn't showing its telegraph");
                    }

                    double hudRight = hud.TranslatePoint(new Point(hud.Bounds.Width, 0), screen.View)!.Value.X;
                    double spriteLeft = screen.Sprite.TranslatePoint(default, screen.View)!.Value.X;
                    if (hudRight >= spriteLeft)
                    {
                        found.Add($"{label}: the boss's status should be in the left rail");
                    }

                    NineSliceFrame feedback = RenderHost.Find<NineSliceFrame>(screen.View, card => card.Name == "FeedbackCard");
                    Rect feedbackOnScreen = new Rect(feedback.Bounds.Size).TransformToAABB(feedback.TransformToVisual(screen.Window)!.Value);
                    Grid playArea = RenderHost.Find<Grid>(screen.View, grid => grid.Name == "PlayArea");
                    Rect playAreaOnScreen = new Rect(playArea.Bounds.Size).TransformToAABB(playArea.TransformToVisual(screen.Window)!.Value);
                    if (feedbackOnScreen.Bottom > playAreaOnScreen.Bottom + 0.5)
                    {
                        found.Add($"{label}: the feedback card extends past the play area ({feedbackOnScreen.Bottom:F1} > {playAreaOnScreen.Bottom:F1})");
                    }

                    found.AddRange(TextContrast.SmallText(screen.Window).Select(problem => $"{label}: {problem}"));
                    found.AddRange(LookGates.Outside(screen.Window, "18-arcade-game").Select(problem => $"{label}: {problem}"));
                    found.AddRange(TextContrast.Measure(screen.Window, frame, redraw: false).Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
                    found.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{label}: {entry}"));
                    return found;
                }
                finally
                {
                    Close(screen.Window, screen.Game);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            cancellationToken);

        problems.Should().BeEmpty();
    }

    private static BossScreen Open(string bossId, ThemeVariant theme, int width, int height, bool reducedMotion = false, int? hp = null)
    {
        var stage = new ArcadeStage(catalog: WithBoss(bossId, hp));
        ArcadeGameView view = stage.Game();
        view.ReducedMotion = reducedMotion;
        var game = (ArcadeGameViewModel)view.DataContext!;
        Window window = RenderHost.Show(view, theme, width, height);
        RenderHost.Pump(4);
        BossSprite sprite = RenderHost.Find<BossSprite>(view);
        return new BossScreen(stage, view, game, window, sprite);
    }

    // HP the stage's first traced word takes below half (the same seed and word score the same): the next word enters
    // phase 2.
    private static int PhaseTwoHp(string bossId)
    {
        BossScreen screen = Open(bossId, ThemeVariant.Dark, 800, 600);
        try
        {
            screen.Stage.TraceFreshWord(screen.Game);
            int score = screen.Game.Session!.Score;
            return score + (score / 2);
        }
        finally
        {
            Close(screen.Window, screen.Game);
        }
    }

    private static void Close(Window window, ArcadeGameViewModel game)
    {
        window.Close();
        game.Dispose();
        RenderHost.Pump(1);
    }

    // Requests an animation frame and forces the headless renderer's ticks until it fires (the sprite's clock runs on
    // the top level's animation frames).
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

    private static Rect OnScreen(Control control, Window window) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);

    private static double Median(double[] samples) => samples.Length == 0 ? 0 : samples.Order().ElementAt(samples.Length / 2);

    private static long Median(long[] samples) => samples.Length == 0 ? 0 : samples.Order().ElementAt(samples.Length / 2);

    private sealed record BossScreen(ArcadeStage Stage, ArcadeGameView View, ArcadeGameViewModel Game, Window Window, BossSprite Sprite);
}
