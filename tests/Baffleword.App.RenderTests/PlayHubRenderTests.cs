// <copyright file="PlayHubRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Moq;
using Xunit;

/// <summary>
/// TASK-M2-SETUP: the main menu's single Play button and the Play hub, rendered in both themes at the default and the
/// minimum window size: the Tournament cards show their rules and work from the keyboard. Since M4 today's Dailies
/// lead the hub and fit 800 x 600 with the Back button; the play styles and the board code scroll into view. Since
/// M-UI-3 the Daily and each play style carry a Scape button naming the scape their rounds show.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class PlayHubRenderTests
{
    private const double MinimumWidth = 800;
    private const double MinimumHeight = 600;

    [Fact(Timeout = 60_000)]
    public async Task MainMenuAndPlayHub_AreCapturedInBothThemes()
    {
        List<string> files = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> saved = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    saved.Add(Capture(new MainMenuView { DataContext = Screens.MainMenu() }, theme, 900, 700, $"{name}-main-menu.png"));
                    saved.Add(Capture(new MainMenuView { DataContext = Screens.MainMenu() }, theme, MinimumWidth, MinimumHeight, $"{name}-main-menu-800x600.png"));
                    saved.Add(Capture(new MainMenuView { DataContext = Screens.MainMenu() }, theme, MinimumWidth, MinimumHeight, $"{name}-main-menu-keyboard-focus-800x600.png", PressTab));
                    saved.Add(Capture(new PlayView { DataContext = Screens.Play(GameSetup.Tournament(GameMode.BigBoard)) }, theme, 900, 700, $"{name}-play-hub.png"));
                    saved.Add(Capture(new PlayView { DataContext = Screens.Play(GameSetup.Tournament(GameMode.BigBoard)) }, theme, MinimumWidth, MinimumHeight, $"{name}-play-hub-800x600.png"));
                    saved.Add(Capture(new PlayView { DataContext = Screens.Play() }, theme, MinimumWidth, MinimumHeight, $"{name}-play-hub-keyboard-focus-800x600.png", FocusSecondCardByKeyboard));
                    saved.Add(Capture(new StartupErrorView { DataContext = Screens.StartupError(Screens.NewerDatabase()) }, theme, MinimumWidth, MinimumHeight, $"{name}-startup-error-newer-database-800x600.png"));
                    saved.Add(Capture(new StartupErrorView { DataContext = Screens.StartupError(Screens.FailedMigration()) }, theme, MinimumWidth, MinimumHeight, $"{name}-startup-error-migration-800x600.png"));
                }

                IReadOnlyList<string> problems = RenderLogSink.Instance.Drain();
                problems.Should().BeEmpty("the screens render without style or resource errors");
                return saved;
            },
            TestContext.Current.CancellationToken);

        files.Should().HaveCount(16).And.OnlyContain(f => File.Exists(f) && new FileInfo(f).Length > 0);
    }

    [Fact(Timeout = 60_000)]
    public async Task MainMenu_HasOnePrimaryPlayButton_InPlaceOfTheBoardButtons()
    {
        (List<string> Primary, List<string> Secondary) labels = await RenderHost.Session.Dispatch(
            () =>
            {
                Window window = RenderHost.Show(new MainMenuView { DataContext = Screens.MainMenu() }, ThemeVariant.Light);
                try
                {
                    List<Button> buttons = RenderHost.FindAll<Button>(window, b => b.IsEffectivelyVisible);
                    return (
                        buttons.Where(b => b.Classes.Contains("primary")).Select(b => b.Content?.ToString() ?? string.Empty).ToList(),
                        buttons.Where(b => b.Classes.Contains("secondary")).Select(b => b.Content?.ToString() ?? string.Empty).ToList());
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        labels.Primary.Should().Equal("Play");
        labels.Secondary.Should().NotContain(["Standard", "Big Board", "Super Board"], "the boards are chosen on the Play hub");
        labels.Secondary.Should().Contain(["High Scores", "Achievements", "Statistics", "How to Play", "Settings", "About"]);
    }

    [Fact(Timeout = 60_000)]
    public async Task PlayHub_ShowsTheDailyFirst_ThenTournamentCasualAndCustom_ThenTheBoardCode_WithTheirRules()
    {
        (List<string> Sections, List<List<string>> Cards, List<string> Scapes) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                Window window = RenderHost.Show(new PlayView { DataContext = Screens.Play() }, ThemeVariant.Dark, MinimumWidth, MinimumHeight);
                try
                {
                    List<string> sections = RenderHost.FindAll<TextBlock>(window, t => t.Classes.Contains("h2") && t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty).ToList();
                    List<List<string>> cards = SetupCards(window)
                        .Select(card => RenderHost.FindAll<TextBlock>(card, t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!).ToList())
                        .ToList();
                    List<string> scapes = RenderHost.FindAll<Button>(window, b => b.Classes.Contains("scape-button") && b.IsEffectivelyVisible).Select(b => b.Content as string ?? string.Empty).ToList();
                    return (sections, cards, scapes);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Sections.Should().Equal(
            ["Daily", "Tournament", "Casual", "Custom", "Variants", "Math", "Arcade", "Online Play", "Board Code"],
            "today's Dailies lead, then the implemented play styles with Tournament first, then the Variants row, the Arcade's card, then the board code; no placeholders");
        shown.Cards.Should().HaveCount(7);
        shown.Cards[0].Should().Contain(["Standard", "4 × 4", "3:00", "3+ letters", "Play"]);
        shown.Cards[1].Should().Contain(["Big Board", "5 × 5", "3:00", "4+ letters", "Play"]);
        shown.Cards[2].Should().Contain(["Super Board", "6 × 6", "4:00", "4+ letters", "Play"]);
        shown.Cards.Take(3).Should().OnlyContain(card => card.Count >= 9 && !card.Contains("Hints"), "each Tournament card has a title, a description, three rules and its Play label");
        shown.Cards[3].Should().Contain(["Standard", "4 × 4", "No timer", "3+ letters", "Hints", "On", "Play"]);
        shown.Cards[4].Should().Contain(["Big Board", "5 × 5", "No timer", "4+ letters", "Hints", "On", "Play"]);
        shown.Cards[5].Should().Contain(["Super Board", "6 × 6", "No timer", "4+ letters", "Hints", "On", "Play"]);
        shown.Cards[6].Should().Contain(["Custom", "4 × 4", "3:00", "3+ letters", "Hints", "On", "Set Up"], "the Custom card shows the rules it will start from");
        shown.Scapes.Should().Equal(
            ["Scape: Daily Sunrise Terrace", "Scape: Championship Hall", "Scape: Lazy Morning Café", "Scape: Lazy Morning Café"],
            "the Daily, Tournament, Casual and Custom each name the scape their rounds show; Casual and Custom share one");
    }

    [Fact(Timeout = 60_000)]
    public async Task PlayHub_FitsTheMinimumWindowSize_InBothThemes()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Window window = RenderHost.Show(new PlayView { DataContext = Screens.Play(GameSetup.Tournament(GameMode.Standard)) }, theme, MinimumWidth, MinimumHeight);
                    try
                    {
                        // The hub scrolls, but today's Dailies (heading and three cards) and the Back button are on screen
                        // at once without scrolling; every play style and the board code scroll fully into view.
                        string name = RenderHost.Name(theme);
                        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
                        var viewport = new Rect(scroller.TranslatePoint(default, window)!.Value, scroller.Viewport);
                        List<NineSliceFrame> dailies = RenderHost.FindAll<NineSliceFrame>(window, f => f.Classes.Contains("daily-card"));
                        if (dailies.Count != 3)
                        {
                            found.Add($"{name}: {dailies.Count} Daily cards, expected 3");
                        }

                        found.AddRange(dailies
                            .Select(card => (Card: card, Rect: new Rect(card.TranslatePoint(default, window)!.Value, card.Bounds.Size)))
                            .Where(x => !viewport.Contains(x.Rect))
                            .Select(x => $"{name}: Daily card '{(x.Card.DataContext as DailyCardViewModel)?.Title}' at {x.Rect} is not fully visible without scrolling"));
                        if (dailies.Select(card => card.Bounds.Height).Distinct().Count() != 1)
                        {
                            found.Add($"{name}: the Daily cards differ in height");
                        }

                        List<Button> cards = SetupCards(window);
                        scroller.Offset = new Vector(0, Math.Max(0, cards[0].TranslatePoint(default, (Visual)scroller.Content!)!.Value.Y - 8));
                        RenderHost.Pump(4);
                        found.AddRange(cards.Take(3)
                            .Select(card => (Card: card, Rect: new Rect(card.TranslatePoint(default, window)!.Value, card.Bounds.Size)))
                            .Where(x => !viewport.Contains(x.Rect))
                            .Select(x => $"{name}: Tournament card '{(x.Card.DataContext as SetupCardViewModel)?.Title}' at {x.Rect} cannot be scrolled fully into view"));
                        Button back = RenderHost.Find<Button>(window, b => (b.Content as string) == "Back to Menu");
                        var backRect = new Rect(back.TranslatePoint(default, window)!.Value, back.Bounds.Size);
                        if (!new Rect(window.ClientSize).Contains(backRect))
                        {
                            found.Add($"{name}: the Back button at {backRect} is off screen");
                        }

                        if (scroller.Bounds.Width > window.ClientSize.Width + 0.5 || scroller.Extent.Width > scroller.Viewport.Width + 0.5)
                        {
                            found.Add($"{name}: the hub scrolls sideways");
                        }

                        // Every later card can be scrolled fully into view.
                        scroller.Offset = new Vector(0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height));
                        RenderHost.Pump(4);
                        Button custom = cards[^1];
                        StackPanel code = RenderHost.Find<StackPanel>(window, p => p.Name == "BoardCodeSection");
                        var codeRect = new Rect(code.TranslatePoint(default, window)!.Value, code.Bounds.Size);
                        if (!viewport.Contains(codeRect))
                        {
                            found.Add($"{name}: the board code at {codeRect} cannot be scrolled fully into view");
                        }

                        scroller.Offset = new Vector(0, Math.Max(0, custom.TranslatePoint(default, (Visual)scroller.Content!)!.Value.Y - 8));
                        RenderHost.Pump(4);
                        var customRect = new Rect(custom.TranslatePoint(default, window)!.Value, custom.Bounds.Size);
                        if (!viewport.Contains(customRect))
                        {
                            found.Add($"{name}: the Custom card at {customRect} cannot be scrolled fully into view");
                        }

                        foreach ((string section, IEnumerable<Button> sectionCards) in new[] { ("Tournament", cards.Take(3)), ("Casual", cards.Skip(3).Take(3)) })
                        {
                            if (sectionCards.Select(card => card.Bounds.Height).Distinct().Count() != 1)
                            {
                                found.Add($"{name}: the {section} cards differ in height");
                            }
                        }
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty("today's Dailies and the Back button fit an 800 x 600 window, and the rest scrolls into view");
    }

    [Fact(Timeout = 60_000)]
    public async Task PlayHub_IsKeyboardDriven_TabMovesBetweenCards_AndEnterStartsTheFocusedOne()
    {
        var selected = new List<GameSetup>();
        var session = new Mock<IGameSession>();
        session.Setup(s => s.LoadLastSetupAsync()).ReturnsAsync((GameSetup?)null);
        session.Setup(s => s.SelectAsync(It.IsAny<GameSetup>())).Callback<GameSetup>(selected.Add).Returns(Task.CompletedTask);
        var navigation = new Mock<INavigationService>();

        (bool AllFocusable, string? AfterTab, bool OnSetupCard, string? RingProblem) result = await RenderHost.Session.Dispatch(
            () =>
            {
                Window window = RenderHost.Show(new PlayView { DataContext = Screens.Play(session: session.Object, navigation: navigation.Object) }, ThemeVariant.Light);
                try
                {
                    List<Button> cards = SetupCards(window);
                    bool focusable = cards.Count == 7 && cards.TrueForAll(card => card.Focusable && card.IsTabStop && card.IsEffectivelyEnabled);

                    cards[0].Focus(NavigationMethod.Tab);
                    RenderHost.Pump();
                    window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                    window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                    RenderHost.Pump();

                    var focused = window.FocusManager?.GetFocusedElement() as Button;
                    string? afterTab = (focused?.DataContext as SetupCardViewModel)?.Title;
                    NineSliceFrame frame = RenderHost.Find<NineSliceFrame>(focused ?? cards[0], f => f.Name == "ButtonBorder");
                    bool onSetupCard = focused is not null && focused.Classes.Contains("setup-card");
                    string? ringProblem = FocusRings.Problem(window, frame, ThemeVariant.Light);

                    window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    RenderHost.Pump();

                    return (focusable, afterTab, onSetupCard, ringProblem);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        result.AllFocusable.Should().BeTrue("every card is a focusable tab stop");
        result.AfterTab.Should().Be("Big Board", "Tab moves from the first card to the next");
        result.OnSetupCard.Should().BeTrue("focus moves between the setup cards");
        result.RingProblem.Should().BeNull("keyboard focus draws the two-tone focus ring around the focused card");
        selected.Should().Equal([GameSetup.Tournament(GameMode.BigBoard)], "Enter starts the focused card's setup");
        navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Theory(Timeout = 60_000)]
    [InlineData(800)]
    [InlineData(1280)]
    public async Task EveryBoardCard_CentersItsPictureNameAndRules_AndTheLastPlayedTagMovesNothing(double width)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    // Tall enough for the whole hub, at one scale, so every section is measured and captured at once.
                    string name = RenderHost.Name(theme);
                    PlayViewModel hub = Screens.Play(GameSetup.Tournament(GameMode.BigBoard));
                    Window window = RenderHost.Show(new PlayView { DataContext = hub }, theme, width, 2600, UiSize.Percent100);
                    try
                    {
                        RenderHost.SaveCapture(window, $"play-hub/{name}-whole-{width:0}.png");
                        List<Control> cards =
                        [
                            .. SetupCards(window),
                            .. RenderHost.FindAll<NineSliceFrame>(window, f => f.Classes.Contains("daily-card") || f.Classes.Contains("variant-card")),
                        ];
                        if (cards.Count < 9)
                        {
                            found.Add($"{name}: {cards.Count} cards, expected the Dailies, the play styles and the variants");
                        }

                        foreach (Control card in cards)
                        {
                            string title = RenderHost.FindAll<TextBlock>(card, t => t.Classes.Contains("card-title"))[0].Text!;
                            Control[] centered =
                            [
                                .. RenderHost.FindAll<ItemsControl>(card, i => i.ItemsSource is IEnumerable<int> && i.IsEffectivelyVisible),
                                .. RenderHost.FindAll<NineSliceFrame>(card, f => f.Classes.Contains("variant-tile")),
                                .. RenderHost.FindAll<TextBlock>(card, t => t.IsEffectivelyVisible && (t.Classes.Contains("card-title") || t.Classes.Contains("card-description"))),
                                .. RenderHost.FindAll<Border>(card, b => b.IsEffectivelyVisible && b.Classes.Contains("last-played")),
                            ];
                            if (centered.Length < 3)
                            {
                                found.Add($"{name}, {title}: only {centered.Length} parts found, expected its picture, name and description");
                            }

                            List<Border> cells = RenderHost.FindAll<Border>(card, b => b.Classes.Contains("preview-cell"));
                            if (cells.Select(cell => (Math.Round(cell.Bounds.Width, 2), Math.Round(cell.Bounds.Height, 2))).Distinct().Count() > 1)
                            {
                                found.Add($"{name}, {title}: its miniature board's cells differ in size");
                            }

                            found.AddRange(centered
                                .Select(part => (Part: part, Offset: part.TranslatePoint(new Point(part.Bounds.Width / 2, 0), card)!.Value.X - (card.Bounds.Width / 2)))
                                .Where(x => Math.Abs(x.Offset) > 1)
                                .Select(x => $"{name}, {title}: its {x.Part.GetType().Name} ({string.Join(' ', x.Part.Classes)}) is {x.Offset:F1} px off center"));
                        }

                        double[] rows = [.. SetupCards(window).GroupBy(card => Math.Round(card.TranslatePoint(default, window)!.Value.Y)).Select(row => row.Sum(card => card.Bounds.Width + card.Margin.Left + card.Margin.Right))];
                        if (rows.Max() - rows.Min() > 1)
                        {
                            found.Add($"{name}: a play style's cards leave part of their row empty ({string.Join(", ", rows)})");
                        }

                        List<double> titles = [.. SetupCards(window).Take(3).Select(card => RenderHost.FindAll<TextBlock>(card, t => t.Classes.Contains("card-title"))[0].TranslatePoint(default, window)!.Value.Y)];
                        if (titles.Max() - titles.Min() > 0.5)
                        {
                            found.Add($"{name}: the Tournament names do not line up ({string.Join(", ", titles)})");
                        }
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                found.AddRange(RenderLogSink.Instance.Drain());
                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static List<Button> SetupCards(Visual root) => RenderHost.FindAll<Button>(root, b => b.Classes.Contains("setup-card"));

    private static void FocusSecondCardByKeyboard(Window window)
    {
        SetupCards(window)[0].Focus(NavigationMethod.Tab);
        RenderHost.Pump();
        PressTab(window);
    }

    private static void PressTab(Window window)
    {
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        RenderHost.Pump();
    }

    private static string Capture(Control view, ThemeVariant theme, double width, double height, string fileName, Action<Window>? afterShow = null)
    {
        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            afterShow?.Invoke(window);
            return RenderHost.SaveCapture(window, fileName);
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }
}
