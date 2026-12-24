// <copyright file="ArcadeScreensRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Avalonia;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The Arcade screens on screen. The hub, a level being played, Endless, a cleared
/// level, the shop and the pause menu each fit the window and keep their text at least 14 px and readable (4.5:1) at
/// 800 × 600, 1280 × 720, 1920 × 1080 and 1280 × 800 (the Steam Deck) in both themes, with a capture of each for review;
/// the title shows a new player Verdant Meadow's prop alone, and a world's prop as soon as a save reaches it; a word is
/// traced with the pointer alone; keys 1 to 3 use the consumable slots once per press (a held key's repeats don't), and
/// letter keys type nothing; the shop dims an offer the wallet can't pay or the bank can't take, with the reason.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ArcadeScreensRenderTests
{
    private static readonly (int Width, int Height)[] _sizes = [(800, 600), (1280, 720), (1920, 1080), (1280, 800)];

    private static readonly string[] _hudFrames = ["Hud", "WalletFrame", "SlotRail", "FeedbackCard"];

    public static TheoryData<string> ScreenIds { get; } = ["hub", "game", "endless", "level-complete", "shop", "paused"];

    [Theory(Timeout = 90_000)]
    [InlineData(800, 600)]
    [InlineData(1280, 800)]
    public async Task EveryBankItemFitsWithOneQuantityBesideItsName(int width, int height)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(catalog: ArcadeCatalog.Default);
                ArcadeGameView view = stage.Game();
                using var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, width, height);
                try
                {
                    ArcadeSlotViewModel slot = game.Slots[0];
                    Button action = RenderHost.Find<Button>(view, b => b.DataContext == slot);
                    IEnumerable<TextBlock> Labels() => action.GetVisualDescendants().OfType<TextBlock>().Where(label => label.IsEffectivelyVisible);
                    foreach (ConsumableDefinition item in stage.Catalog.Economy.Consumables)
                    {
                        slot.Fill(item, stage.Catalog.Economy.StackCap);
                        RenderHost.Pump(2);
                        var labels = Labels().ToList();
                        labels.Select(label => label.Text).Should().Equal(item.Name, slot.CountText);
                        TextBlock name = labels.Single(label => label.Text == item.Name);
                        TextBlock count = labels.Single(label => label.Text == slot.CountText);
                        name.TextLayout.Width.Should().BeLessThanOrEqualTo(name.Bounds.Width + 1, item.Name);
                        name.TextLayout.Height.Should().BeLessThanOrEqualTo(name.Bounds.Height + 1, item.Name);
                        (InWindow(count, window).Left - InWindow(name, window).Right).Should().BeGreaterThanOrEqualTo(4, item.Name);
                    }

                    slot.Fill(stage.Catalog.Economy.Consumables[0], 0);
                    RenderHost.Pump(2);
                    action.IsEffectivelyVisible.Should().BeFalse();
                    RenderHost.FindAll<TextBlock>(view, label => label.IsEffectivelyVisible && label.Text == "Used up").Should().ContainSingle();
                    slot.Fill(null, 0);
                    RenderHost.Pump(2);
                    action.IsEffectivelyVisible.Should().BeFalse();
                    Labels().Should().BeEmpty();
                    RenderHost.FindAll<TextBlock>(view, label => label.IsEffectivelyVisible && label.Text == "Used up").Should().BeEmpty();
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(ScreenIds))]
    public async Task EachArcadeScreen_FitsAndReads_AtEverySize_InBothThemes(string screen)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach ((int width, int height) in _sizes)
                {
                    foreach (ThemeVariant theme in RenderHost.Themes)
                    {
                        string label = string.Create(CultureInfo.InvariantCulture, $"{screen} at {width} x {height} ({RenderHost.Name(theme)})");
                        Control view = Build(screen);
                        Window window = RenderHost.Show(view, theme, width, height);
                        try
                        {
                            RenderHost.SettleUntilStill(window, Screens.SettleTime);
                            RawFrame shown = RawFrame.Last(window);
                            shown.SavePng(Path.Combine("arcade", string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"), $"{RenderHost.Name(theme)}-{screen}.png"));
                            problems.AddRange(TextContrast.SmallText(window).Select(problem => $"{label}: {problem}"));
                            problems.AddRange(TextContrast.Measure(window, shown, redraw: false).Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
                            foreach (Control part in KeyParts(window, screen))
                            {
                                if (!Inside(window, part))
                                {
                                    problems.Add($"{label}: {part.Name} doesn't fit the window ({InWindow(part, window)})");
                                }
                            }

                            if (screen is "game" or "endless")
                            {
                                foreach (string name in _hudFrames)
                                {
                                    CheckContentInsideFrame((NineSliceFrame)Named(window, name), label, problems);
                                }
                            }

                            problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{label}: {entry}"));
                        }
                        finally
                        {
                            window.Close();
                            (view.DataContext as IDisposable)?.Dispose();
                            RenderHost.Pump(1);
                        }
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 120_000)]
    public async Task ReachingAnotherWorld_KeepsTheTitleNavigationInPlace_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var service = new ArcadeProgressService(ArcadeCatalog.Default, new StageProgressStore());
                    using var progress = new ArcadeWorldProgress(service, NullLogger<ArcadeWorldProgress>.Instance, action => action());
                    Window window = RenderHost.Show(new MainMenuView { DataContext = new MainMenuViewModel(Screens.Navigation(), progress, Screens.AppExit()) }, theme, 1280, 800);
                    try
                    {
                        LivingScene scene = RenderHost.Find<LivingScene>(window);
                        RenderHost.PumpUntil(() => scene.Diagnostics.HasTextures, "the title scene");
                        RenderHost.Pump();
                        Button play = RenderHost.Find<Button>(window, button => button.Name == "PlayButton");
                        Rect before = play.Bounds;
                        RenderHost.SaveCapture(window, $"arcade/{RenderHost.Name(theme)}-title-new-player.png");

                        // Six three-star levels make 18 stars, which reach Glacier Peaks.
                        for (int level = 1; level <= 6; level++)
                        {
                            service.RecordLevelAsync(new ArcadeLevelResult { WorldId = "meadow", Level = level, Score = 9000, Stars = 3 }).GetAwaiter().GetResult();
                        }

                        RenderHost.Pump();
                        if (!progress.HasReached("glacier-peaks") || play.Bounds != before || !play.IsEffectivelyVisible)
                        {
                            problems.Add("Unlocking Glacier Peaks disturbed the title navigation.");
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
    public async Task AWord_IsTracedWithThePointerAlone()
    {
        (int score, string feedback, string typed, string traced, bool shown, double heldBack, bool shownAfter) = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage();
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                ArcadeTileViewModel[] run = [.. Enumerable.Range(0, 3).Select(column => game.Tiles.Single(tile => tile.Row == 3 && tile.Column == column))];
                if (run.Any(tile => tile.IsWildcard))
                {
                    run = [.. Enumerable.Range(0, 3).Select(row => game.Tiles.Single(tile => tile.Row == row + 1 && tile.Column == 3))];
                }

                stage.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    // Letter keys type nothing: the board answers to the pointer only.
                    window.KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.A, "a");
                    window.KeyRelease(Key.A, RawInputModifiers.None, PhysicalKey.A, "a");
                    string typedNow = game.CurrentWord;

                    window.MouseDown(Centre(window, Face(window, run[0])), MouseButton.Left);
                    window.MouseMove(Centre(window, Face(window, run[1])), RawInputModifiers.LeftMouseButton);
                    window.MouseMove(Centre(window, Face(window, run[2])), RawInputModifiers.LeftMouseButton);
                    RenderHost.Pump(2);

                    // Under the board, the letters in hand take the message's place until the word is let go.
                    TextBlock line = RenderHost.Find<TextBlock>(view, text => text.Name == "CurrentWordLine");
                    TextBlock message = RenderHost.Find<TextBlock>(view, text => text.Name == "Feedback");
                    bool reads = line.IsEffectivelyVisible && line.Text == string.Concat(run.Select(tile => tile.Letter));
                    string inHand = line.Text ?? string.Empty;
                    double messageOpacity = ((Control)message.Parent!).Opacity;
                    window.MouseUp(Centre(window, Face(window, run[2])), MouseButton.Left);
                    RenderHost.Pump(4);
                    return (game.Score, game.FeedbackText, typedNow, inHand, reads, messageOpacity, line.IsEffectivelyVisible);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        typed.Should().BeEmpty("a key never types a letter on the board");
        score.Should().BeGreaterThan(0);
        feedback.Should().Contain("+");
        shown.Should().BeTrue($"the bar under the board shows the letters being traced, and showed \"{traced}\"");
        heldBack.Should().Be(0, "the message gives way to the word in hand");
        shownAfter.Should().BeFalse("the message returns when the word is let go");
    }

    [Fact(Timeout = 60_000)]
    public async Task KeysOneToThree_UseTheConsumableSlots()
    {
        (int before, int after, bool slowed, Rect beforeUse, Rect afterUse) = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: [new("slow-mo", 2)]);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    RenderHost.Pump(4);
                    int count = game.Slots[0].Count;
                    Control tray = Named(view, "BoardTray");
                    Rect boardBounds = InWindow(tray, window);
                    view.Focus();
                    window.KeyPress(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
                    window.KeyRelease(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
                    RenderHost.Pump(4);
                    return (count, game.Slots[0].Count, game.IsSlowed, boardBounds, InWindow(tray, window));
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        (before, after, slowed).Should().Be((2, 1, true), "key 1 used the Slow-mo in the first slot");
        afterUse.Should().Be(beforeUse, "the clock effect and its feedback leave the trace area steady");
    }

    [Fact(Timeout = 60_000)]
    public async Task AHeldKey_UsesItsSlotOnce_UntilItIsReleased_OrTheScreenLosesTheKeyboard()
    {
        (int whileHeld, int pressedAgain, int afterFocusLoss) = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: [new("plus-15", 5)]);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                var elsewhere = new Button { Content = "Elsewhere" };
                var content = new DockPanel();
                DockPanel.SetDock(elsewhere, Dock.Top);
                content.Children.Add(elsewhere);
                content.Children.Add(view);
                Window window = RenderHost.Show(content, ThemeVariant.Light, 1280, 800);
                try
                {
                    // The platform repeats a held key's key-down, with no release between.
                    view.Focus();
                    Press();
                    Press();
                    Press();
                    RenderHost.Pump(2);
                    int held = game.Slots[0].Count;

                    window.KeyRelease(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
                    Press();
                    RenderHost.Pump(2);
                    int again = game.Slots[0].Count;

                    // Still held as the keyboard goes elsewhere, so its release is never heard here; the next press counts.
                    elsewhere.Focus();
                    RenderHost.Pump(1);
                    view.Focus();
                    Press();
                    RenderHost.Pump(2);
                    return (held, again, game.Slots[0].Count);

                    void Press() => window.KeyPress(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        whileHeld.Should().Be(4, "three key-downs of one held key use the slot once");
        pressedAgain.Should().Be(3, "released and pressed again, it uses the slot again");
        afterFocusLoss.Should().Be(2, "a key held while the keyboard went elsewhere doesn't block its next press");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheLevelsResult_ThenTheShop_ShowWhatTheRunEarned_AndMarkWhatCantBeBought()
    {
        (List<string> texts, List<(string Name, bool Primary, bool Unbuyable)> buttons) = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = ArcadeScreenBuilds.Shop();
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.SettleUntilStill(window, Screens.SettleTime);
                    List<string> shown = [.. RenderHost.FindAll<TextBlock>(window, text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)).Select(text => text.Text!)];
                    List<(string, bool, bool)> offers = [.. RenderHost.FindAll<Button>(window, button => button.IsEffectivelyVisible && button.DataContext is ArcadeShopOfferViewModel)
                        .Select(button => (((ArcadeShopOfferViewModel)button.DataContext!).Name, button.Classes.Contains("primary"), button.Classes.Contains("unbuyable")))];
                    return (shown, offers);
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        texts.Should().Contain(["Shop", "Deal", "Not enough coins", "Your bank is full"]);
        texts.Should().Contain("Stock up for level 2.", "the coin counter shows the coins once");
        texts.Count(text => text.EndsWith(" coins", StringComparison.Ordinal) && char.IsDigit(text[0])).Should().Be(3, "three offers, each with its price");
        buttons.Should().Equal(
            [("Slow-mo", true, true), ("+15 s", true, false), ("Hint", true, true)],
            "Slow-mo costs more than the 50 coins and the bank holds all the Hints it keeps, so both are marked unbuyable");
    }

    [Theory(Timeout = 60_000)]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task TheShopWithExtraLife_KeepsNextLevelInViewWhileOffersScroll(string themeName)
    {
        const string ExtraLife = """
            "extraLife": { "id": "extra-life", "name": "Extra Life", "effect": "extraLife", "seconds": 30, "price": 150, "icon": "extra_life", "description": "Continue a failed level with 30 more seconds. You keep the board, score, and current boss health. An Extra Life stays in the bank until you decide to spend it on the failed level screen. Only one can be used per run, so save it for a level where a little more time makes the difference." },
            "consumables": [
            """;
        ArcadeCatalog catalog = ArcadeCatalog.Parse(ArcadeStage.StageCatalog.Replace("\"consumables\": [", ExtraLife, StringComparison.Ordinal), ModifierCatalog.Default);
        ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        (bool FooterFits, bool Scrolls, bool ExtraLifeFits) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = ArcadeScreenBuilds.Shop(catalog);
                Window window = RenderHost.Show(view, theme, 800, 600);
                try
                {
                    RenderHost.SettleUntilStill(window, Screens.SettleTime);
                    var scroller = RenderHost.Find<ScrollViewer>(window, control => control.Name == "ShopScroller");
                    var next = RenderHost.Find<Button>(window, control => control.Name == "NextLevelButton");
                    var life = RenderHost.Find<Button>(window, control => control.DataContext is ArcadeShopOfferViewModel { Name: "Extra Life" });
                    bool scrolls = scroller.Extent.Height > scroller.Viewport.Height;
                    scroller.Offset = new Vector(0, scroller.Extent.Height - scroller.Viewport.Height);
                    RenderHost.Pump();
                    double footerBottom = next.TranslatePoint(new Point(0, next.Bounds.Height), window)!.Value.Y;
                    double offerBottom = life.TranslatePoint(new Point(0, life.Bounds.Height), scroller)!.Value.Y;
                    return (footerBottom <= window.ClientSize.Height, scrolls, offerBottom <= scroller.Viewport.Height);
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((true, true, true));
    }

    [Theory(Timeout = 60_000)]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task AnOfferThePlayerCantBuy_DrawsTheDisabledArt_StaysEnabled_KeepsItsLabelReadable_AndItsReasonClearOfTheEdge(string themeName)
    {
        ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                Control view = ArcadeScreenBuilds.Shop();
                Window window = RenderHost.Show(view, theme, 1280, 800);
                try
                {
                    RenderHost.SettleUntilStill(window, Screens.SettleTime);
                    List<TextContrastReading> readings = TextContrast.Measure(window);
                    foreach (Button button in RenderHost.FindAll<Button>(window, b => b.Name == "BuyButton" && b.DataContext is ArcadeShopOfferViewModel { CanBuy: false }))
                    {
                        string name = ((ArcadeShopOfferViewModel)button.DataContext!).Name;
                        NineSliceFrame frame = RenderHost.Find<NineSliceFrame>(button, f => f.Name == "ButtonBorder");

                        // The look's own Disabled art, or its normal art grayed without the fade, so a dark card can't
                        // show through and pull the label below 4.5:1.
                        if (frame.CurrentArt is not (Looks.FrameArt.Disabled or Looks.FrameArt.UnavailableTint))
                        {
                            found.Add($"{name}: draws {frame.CurrentArt}, not the look's Disabled button art");
                        }

                        if (!button.IsEffectivelyEnabled || !button.Command!.CanExecute(null))
                        {
                            found.Add($"{name}: is disabled; it must answer with the reason");
                        }

                        TextBlock label = RenderHost.FindAll<TextBlock>(button, t => t.Text == button.Content as string).Single();
                        if (label.GetSelfAndVisualAncestors().Any(v => v.Opacity < 1))
                        {
                            found.Add($"{name}: its label is faded; an enabled control isn't exempt from the contrast minimum");
                        }

                        TextContrastReading? reading = readings.Find(r => r.Text == label.Text);
                        if (reading is null || reading.Ratio < 4.5)
                        {
                            found.Add($"{name}: its label reads at {reading?.Ratio:F2}:1, below 4.5:1");
                        }

                        NineSliceFrame card = button.GetVisualAncestors().OfType<NineSliceFrame>().First(f => f.Classes.Contains("offer-card"));
                        TextBlock reason = RenderHost.Find<TextBlock>(card, t => t.Name == "CantBuyReasonText");
                        double reasonBottom = reason.TranslatePoint(new Point(0, reason.Bounds.Height), card)!.Value.Y;
                        double room = card.Bounds.Height - reasonBottom;
                        if (room < card.ContentPadding.Bottom - 0.5)
                        {
                            found.Add($"{name}: its reason ends {room:F1} px above the card's bottom edge, inside the card's {card.ContentPadding.Bottom:F1} px rim");
                        }
                    }

                    RenderHost.SaveCapture(window, $"arcade/shop-unbuyable-{themeName}-1280x800.png");
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                    RenderHost.Pump(1);
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static Control Build(string screen) => screen switch
    {
        "hub" => ArcadeScreenBuilds.Hub(),
        "game" => ArcadeScreenBuilds.Game(),
        "endless" => ArcadeScreenBuilds.Endless(),
        "level-complete" => ArcadeScreenBuilds.LevelComplete(),
        "shop" => ArcadeScreenBuilds.Shop(),
        _ => ArcadeScreenBuilds.Paused(),
    };

    // The parts that must be whole on screen at every size.
    private static IEnumerable<Control> KeyParts(Window window, string screen)
    {
        if (screen == "hub")
        {
            yield return Named(window, "WalletSection");
            yield return Named(window, "OtherModesButton");
            yield return RenderHost.Find<Button>(window, button => button.IsEffectivelyVisible && button.DataContext is ArcadeWorldCardViewModel { CanPlay: true });
            yield return Named(window, "BackButton");
            yield break;
        }

        yield return Named(window, "Hud");
        yield return Named(window, "BoardTray");
        yield return Named(window, "SlotRail");
        yield return Named(window, "ComboRail");
        switch (screen)
        {
            case "level-complete":
                yield return Named(window, "ResultCard");
                break;
            case "shop":
                yield return Named(window, "ShopCard");
                break;
            default:
                break;
        }
    }

    private static void CheckContentInsideFrame(NineSliceFrame frame, string label, List<string> problems)
    {
        Rect content = new Rect(frame.Bounds.Size).Deflate(frame.ContentPadding).Inflate(1);
        foreach (TextBlock text in RenderHost.FindAll<TextBlock>(frame, text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)))
        {
            Rect bounds = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(frame)!.Value);
            if (!content.Contains(bounds) || text.TextLayout.Width > text.Bounds.Width + 1 || text.TextLayout.Height > text.Bounds.Height + 1)
            {
                problems.Add($"{label}: '{text.Text}' exceeds its layout inside {frame.Name}");
            }
        }

        foreach (ProgressBar meter in RenderHost.FindAll<ProgressBar>(frame, meter => meter.IsEffectivelyVisible))
        {
            Rect bounds = new Rect(meter.Bounds.Size).TransformToAABB(meter.TransformToVisual(frame)!.Value);
            if (!content.Contains(bounds))
            {
                problems.Add($"{label}: {meter.Name} extends outside the inset of {frame.Name}");
            }
        }
    }

    private static Control Named(Visual root, string name) => RenderHost.Find<Control>(root, control => control.Name == name);

    private static NineSliceFrame Face(Window window, ArcadeTileViewModel tile) =>
        RenderHost.Find<NineSliceFrame>(window, face => ReferenceEquals(face.Tag, tile));

    private static Point Centre(Window window, Visual visual) =>
        visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), window)!.Value;

    // Taken through every transform above it: a board is drawn at its board scale.
    private static Rect InWindow(Visual visual, Window window) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window) ?? throw new InvalidOperationException("Not in the window."));

    private static bool Inside(Window window, Control control) => new Rect(window.ClientSize).Inflate(0.5).Contains(InWindow(control, window));
}
