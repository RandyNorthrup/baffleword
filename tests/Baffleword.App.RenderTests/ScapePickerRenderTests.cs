// <copyright file="ScapePickerRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The scape pickers on the Play hub, rendered: the Daily and each play style have a Scape button naming
/// the scape their rounds show; it opens a dialog of thumbnail cards with names, the seasonal ones and the Arcade worlds
/// marked and the current one chosen; picking a card stores and applies it; the dialog works by keyboard and controller
/// (Tab and the arrow keys, which a controller's D-pad sends, move between the cards; Enter picks; Escape closes and the
/// focus goes back to the button) and fits 800 x 600 in both themes. The readability gates judge the pickers as screens
/// of their own (see <see cref="ReadabilityGateRenderTests"/>).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ScapePickerRenderTests
{
    // Marigold Night's window: both seasonal scapes are offered, and Marigold Night is the Casual default.
    private static readonly DateTimeOffset _marigoldNight = new(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] _casualNames =
    [
        "Beach at Sunset", "Galaxy Vista", "Lazy Morning Café", "Rainy Cabin", "The Library", "Carnival Lights", "Marigold Night", "Verdant Meadow", "Glacier Peaks",
        "Ember Caldera", "Storm Coast", "Shifting Sands", "Clockwork Foundry", "Arcane Library", "Starfall Void", "Neon Arcade", "Emerald Jungle", "Undersea / Atlantis", "Amusement Park",
    ];

    [Fact(Timeout = 60_000)]
    public async Task TheDailyAndEveryPlayStyle_HaveAScapeButton_NamingTheScapeTheirRoundsShow()
    {
        List<(string Label, string Name)> buttons = await RenderHost.Session.Dispatch(
            () =>
            {
                using LookService looks = Looks(new MemorySettings());
                Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, ThemeVariant.Light);
                try
                {
                    return ScapeButtons(window).Select(button => (button.Content as string ?? string.Empty, AutomationProperties.GetName(button) ?? string.Empty)).ToList();
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        buttons.Select(button => button.Label).Should().Equal(
            ["Scape: Daily Sunrise Terrace", "Scape: Championship Hall", "Scape: Marigold Night", "Scape: Marigold Night"],
            "the Daily, then Tournament, Casual and Custom; Casual and Custom share the Casual scape, Marigold Night in its window");
        buttons[1].Name.Should().Be("Tournament scape: Championship Hall. Choose another scape");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheCasualPicker_ShowsThumbnailCards_WithNames_TheSeasonalAndWorldOnesMarked_AndTheCurrentChosen()
    {
        List<(string Name, bool HasPicture, string Mark, bool Chosen)> cards = await RenderHost.Session.Dispatch(
            () =>
            {
                using LookService looks = Looks(new MemorySettings());
                Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, ThemeVariant.Dark, 1280, 800);
                try
                {
                    ScapeButtons(window)[2].Command!.Execute(null);
                    RenderHost.Pump(6);
                    RenderHost.Find<Grid>(window, g => g.Name == "PickerOverlay").IsEffectivelyVisible.Should().BeTrue("the picker opens over the hub");
                    RenderHost.SaveCapture(window, "scapes/picker/dark-casual-marigold-night-1280x800.png");
                    return Cards(window).Select(card => (
                        RenderHost.Find<TextBlock>(card, t => t.Classes.Contains("scape-name")).Text ?? string.Empty,
                        RenderHost.Find<Image>(card).Source is { Size.Width: > 0 },
                        RenderHost.FindAll<Border>(card, b => b.Classes.Contains("scape-mark") && b.IsEffectivelyVisible).Select(b => ((TextBlock)b.Child!).Text).FirstOrDefault() ?? string.Empty,
                        RenderHost.FindAll<Border>(card, b => b.Classes.Contains("scape-chosen")).Any(b => b.IsEffectivelyVisible))).ToList();
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        cards.Select(card => card.Name).Should().Equal(_casualNames, "the year-round scapes by name, the seasonal ones, then every world in world order");
        cards.Should().OnlyContain(card => card.HasPicture && !card.Name.Contains("placeholder", StringComparison.OrdinalIgnoreCase), "every card shows its scape's thumbnail and its name");
        cards.Where(card => card.Mark == "Seasonal").Select(card => card.Name).Should().Equal("Carnival Lights", "Marigold Night");
        cards.Where(card => card.Mark == "Arcade world").Should().HaveCount(12, "each of the twelve reached worlds is marked");
        cards.Where(card => card.Chosen).Select(card => card.Name).Should().Equal(["Marigold Night"], "the scape showing now is marked chosen");
    }

    [Fact(Timeout = 60_000)]
    public async Task PickingACard_StoresTheChoice_ClosesThePicker_AndTheButtonShowsIt()
    {
        var settings = new MemorySettings();
        (string Button, bool Open, string? Stored) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using LookService looks = Looks(settings);
                Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, ThemeVariant.Light);
                try
                {
                    ScapeButtons(window)[1].Command!.Execute(null);
                    RenderHost.Pump(6);
                    Button arena = Cards(window).Single(card => AutomationProperties.GetName(card)!.StartsWith("Arena under the Lights", StringComparison.Ordinal));
                    arena.Command!.Execute(null);
                    RenderHost.Pump(6);
                    return (ScapeButtons(window)[1].Content as string ?? string.Empty, RenderHost.Find<Grid>(window, g => g.Name == "PickerOverlay").IsVisible, settings.GetAsync(LookService.SettingKey(ScapeFamily.Tournament)).Result);
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        result.Stored.Should().Be("tournament-arena", "picking a card stores the choice");
        result.Open.Should().BeFalse("picking closes the picker");
        result.Button.Should().Be("Scape: Arena under the Lights");
    }

    [Fact(Timeout = 60_000)]
    public async Task ThePicker_WorksByKeyboard_TabAndTheArrowsMove_EnterPicks_EscapeCloses_AndFocusReturns()
    {
        var settings = new MemorySettings();
        (string? OnOpen, string? AfterRight, string? AfterLeft, string? AfterTab, string? RingProblem, string? Stored, string? AfterPick, bool OpenAfterEscape, string? AfterEscape) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using LookService looks = Looks(settings);
                Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, ThemeVariant.Light, 1280, 800);
                try
                {
                    Button tournament = ScapeButtons(window)[1];
                    tournament.Focus(NavigationMethod.Tab);
                    RenderHost.Pump();
                    Press(window, Key.Enter);
                    string? onOpen = FocusedCard(window);
                    Press(window, Key.Right);
                    string? afterRight = FocusedCard(window);
                    Press(window, Key.Left);
                    Press(window, Key.Left);
                    string? afterLeft = FocusedCard(window);
                    Press(window, Key.Tab);
                    string? afterTab = FocusedCard(window);
                    var focused = (Button)window.FocusManager!.GetFocusedElement()!;
                    string? ring = FocusRings.Problem(window, RenderHost.Find<NineSliceFrame>(focused, f => f.Name == "ButtonBorder"), ThemeVariant.Light);
                    Press(window, Key.Right);
                    Press(window, Key.Enter);
                    string? afterPick = (window.FocusManager!.GetFocusedElement() as Button)?.Content as string;

                    // Open it again and leave with Escape: nothing more is chosen, and the focus is back on the button.
                    Press(window, Key.Enter);
                    Press(window, Key.Escape);
                    bool open = RenderHost.Find<Grid>(window, g => g.Name == "PickerOverlay").IsVisible;
                    string? afterEscape = (window.FocusManager!.GetFocusedElement() as Button)?.Content as string;
                    return (onOpen, afterRight, afterLeft, afterTab, ring, settings.GetAsync(LookService.SettingKey(ScapeFamily.Tournament)).Result, afterPick, open, afterEscape);
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        result.OnOpen.Should().Be("Championship Hall", "opening the picker puts the focus on the chosen card");
        result.AfterRight.Should().Be("Grand Reading Room", "Right moves to the card on the right");
        result.AfterLeft.Should().Be("Arena under the Lights", "Left moves back, card by card");
        result.AfterTab.Should().Be("Championship Hall", "Tab moves to the next card");
        result.RingProblem.Should().BeNull("the focused card draws the two-tone focus ring");
        result.Stored.Should().Be("tournament-reading-room", "Enter picks the focused card");
        result.AfterPick.Should().Be("Scape: Grand Reading Room", "the focus goes back to the Scape button, which names the new scape");
        result.OpenAfterEscape.Should().BeFalse("Escape closes the picker");
        result.AfterEscape.Should().Be("Scape: Grand Reading Room", "nothing else was chosen, and the focus is back on the button");
    }

    [Fact(Timeout = 60_000)]
    public async Task ThePicker_WorksByController_TheDPadMovesBetweenTheCards()
    {
        (string? OnOpen, string? AfterDown, string? AfterRight) result = await RenderHost.Session.Dispatch(
            () =>
            {
                using LookService looks = Looks(new MemorySettings());
                Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, ThemeVariant.Dark, 1280, 800);
                try
                {
                    ScapeButtons(window)[2].Command!.Execute(null);
                    RenderHost.Pump(6);
                    string? onOpen = FocusedCard(window);
                    Pad(window, Key.Down);
                    string? afterDown = FocusedCard(window);
                    Pad(window, Key.Right);
                    string? afterRight = FocusedCard(window);
                    return (onOpen, afterDown, afterRight);
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        result.OnOpen.Should().Be("Marigold Night");
        result.AfterDown.Should().NotBeNull("the D-pad keeps the focus on the cards").And.NotBe("Marigold Night", "Down moves to the card below");
        result.AfterRight.Should().NotBeNull().And.NotBe(result.AfterDown, "Right moves to the next card");
    }

    [Fact(Timeout = 120_000)]
    public async Task EveryPicker_FitsTheMinimumWindow_InBothThemes_WithEveryCardInReach()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                using LookService looks = Looks(new MemorySettings());
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    for (int family = 0; family < 3; family++)
                    {
                        Window window = RenderHost.Show(new PlayView { DataContext = Hub(looks) }, theme, 800, 600);
                        try
                        {
                            Button button = ScapeButtons(window)[family];
                            string label = $"{RenderHost.Name(theme)} {button.Content}";
                            button.Command!.Execute(null);
                            RenderHost.Pump(6);
                            var client = new Rect(window.ClientSize).Inflate(0.5);
                            NineSliceFrame dialog = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "Dialog");
                            if (!client.Contains(new Rect(dialog.TranslatePoint(default, window)!.Value, dialog.Bounds.Size)))
                            {
                                found.Add($"{label}: the dialog doesn't fit the window");
                            }

                            ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window, s => s.Name == "CardScroller");
                            if (scroller.Extent.Width > scroller.Viewport.Width + 0.5)
                            {
                                found.Add($"{label}: the cards scroll sideways");
                            }

                            var viewport = new Rect(scroller.TranslatePoint(default, window)!.Value, scroller.Viewport).Inflate(0.5);
                            foreach (Button card in Cards(window))
                            {
                                card.BringIntoView();
                                RenderHost.Pump(2);
                                var bounds = new Rect(card.TranslatePoint(default, window)!.Value, card.Bounds.Size);
                                if (!viewport.Contains(bounds))
                                {
                                    found.Add($"{label}: '{AutomationProperties.GetName(card)}' at {bounds} can't be scrolled fully into view");
                                }
                            }

                            Button close = RenderHost.Find<Button>(window, b => b.Name == "CloseButton");
                            if (!client.Contains(new Rect(close.TranslatePoint(default, window)!.Value, close.Bounds.Size)))
                            {
                                found.Add($"{label}: Close is off screen");
                            }

                            RenderHost.SaveCapture(window, $"scapes/picker/{RenderHost.Name(theme)}-{family}-800x600.png");
                        }
                        finally
                        {
                            Close(window);
                        }
                    }
                }

                found.AddRange(RenderLogSink.Instance.Drain());
                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty("every picker fits an 800 x 600 window, and every card scrolls into view");
    }

    // A look service of the test's own over the shipped looks, with every world reached, in Marigold Night's window; it
    // swaps no resources, so the shared look stays as it is.
    private static LookService Looks(MemorySettings settings)
    {
        var looks = new LookService(
            settings,
            new LookAssetLoader(NullLogger<LookAssetLoader>.Instance),
            new NoResourceTarget(),
            new AllWorldsReached(),
            new FixedTimeProvider(_marigoldNight),
            NullLogger<LookService>.Instance);
        looks.LoadAsync().GetAwaiter().GetResult();
        return looks;
    }

    private static PlayViewModel Hub(ILookService looks)
    {
        var session = new Mock<IGameSession>();
        session.Setup(s => s.LoadLastSetupAsync()).ReturnsAsync((GameSetup?)null);
        session.Setup(s => s.LoadLastSetupAsync(It.IsAny<PlayStyle>())).ReturnsAsync((GameSetup?)null);
        var hub = new PlayViewModel(Screens.Navigation(), session.Object, Screens.Daily(), new Mock<IClipboardService>().Object, looks, NullLogger<PlayViewModel>.Instance);
        RenderHost.PumpUntil(() => hub.LoadTask.IsCompleted, "the Play hub");
        return hub;
    }

    // The Daily's, then Tournament's, Casual's and Custom's.
    private static List<Button> ScapeButtons(Visual root) => RenderHost.FindAll<Button>(root, b => b.Classes.Contains("scape-button") && b.IsEffectivelyVisible);

    private static List<Button> Cards(Visual root) => RenderHost.FindAll<Button>(root, b => b.Classes.Contains("scape-card"));

    private static string? FocusedCard(Window window) =>
        window.FocusManager?.GetFocusedElement() is Button { DataContext: ScapeCardViewModel card } button && button.Classes.Contains("scape-card") ? card.Name : null;

    private static void Press(Window window, Key key)
    {
        PhysicalKey physical = key switch
        {
            Key.Enter => PhysicalKey.Enter,
            Key.Escape => PhysicalKey.Escape,
            Key.Tab => PhysicalKey.Tab,
            Key.Left => PhysicalKey.ArrowLeft,
            Key.Right => PhysicalKey.ArrowRight,
            Key.Up => PhysicalKey.ArrowUp,
            _ => PhysicalKey.ArrowDown,
        };
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        RenderHost.Pump(4);
    }

    // A controller's D-pad press, as the platform reports it: a key from the gamepad.
    private static void Pad(Window window, Key key)
    {
        var focused = (Interactive)window.FocusManager!.GetFocusedElement()!;
        focused.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyDeviceType = KeyDeviceType.Gamepad, Source = focused });
        focused.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, KeyDeviceType = KeyDeviceType.Gamepad, Source = focused });
        RenderHost.Pump(4);
    }

    private static void Close(Window window)
    {
        (((Control)window.Content!).DataContext as IDisposable)?.Dispose();
        window.Close();
        RenderHost.Pump(1);
    }

    // Takes the look service's dictionaries and drops them: these tests don't change the shared look.
    private sealed class NoResourceTarget : ILookResourceTarget
    {
        public void Swap(IResourceDictionary? previous, IResourceDictionary replacement)
        {
            // Nothing shows these looks.
        }
    }
}
