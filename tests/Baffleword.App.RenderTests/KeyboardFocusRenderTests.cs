// <copyright file="KeyboardFocusRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Moq;
using Xunit;

/// <summary>
/// In the real main window: every screen and dialog opens with its primary control focused, the arrow keys
/// move the focus by position, the focus ring shows only after a key, and Escape closes what is on top before it goes
/// back.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class KeyboardFocusRenderTests
{
    public static TheoryData<string, string> ScreensAndTheirPrimaryControl => new()
    {
        { "01-main-menu", "Play" },
        { "01c-play-hub", "Play" },
        { "09-settings", "Back" },
        { "06-high-scores", "Back to Menu" },
        { "08-statistics", "Back to Menu" },
        { "10-how-to-play", "Back to Menu" },
        { "11-about", "Back to Menu" },
        { "14-custom-setup", "Start Custom Round" },
        { "04-round-results", "New Round" },
        { "03-game-paused", "Resume" },
        { "02c-game-casual-finish", "Keep Playing" },
        { "18e-arcade-paused", "Resume" },
        { "18c-arcade-level-complete", "Continue to Shop" },
    };

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(ScreensAndTheirPrimaryControl))]
    public async Task AScreenOrDialog_OpensWithItsPrimaryControlFocused(string screenId, string expected)
    {
        string? focused = await RenderHost.Session.Dispatch(
            () =>
            {
                ScreenSpec screen = Screens.All.Single(s => s.Id == screenId);
                Control view = screen.Create(ThemeVariant.Light);
                (MainWindow window, _) = ShowInMainWindow(view);
                try
                {
                    screen.AfterShow?.Invoke(window);
                    RenderHost.Pump(4);
                    return Label(window.FocusManager?.GetFocusedElement());
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        focused.Should().Be(expected, "the screen opens with its primary control focused");
    }

    [Fact(Timeout = 60_000)]
    public async Task OnTheTitle_TheFirstArrowShowsTheRingOnPlay_AndTheNextMoveByPosition()
    {
        (string? OnOpen, bool RingOnOpen, string? FirstDown, bool RingAfterFirst, string? SecondDown, string? ThenUp) result = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == "01-main-menu").Create(ThemeVariant.Dark);
                (MainWindow window, _) = ShowInMainWindow(view);
                try
                {
                    RenderHost.Pump(4);
                    IInputElement? onOpen = window.FocusManager?.GetFocusedElement();
                    bool ringOnOpen = ShowsRing(onOpen);

                    Press(window, Key.Down, PhysicalKey.ArrowDown);
                    IInputElement? first = window.FocusManager?.GetFocusedElement();
                    bool ringAfterFirst = ShowsRing(first);
                    Press(window, Key.Down, PhysicalKey.ArrowDown);
                    string? second = Label(window.FocusManager?.GetFocusedElement());
                    Press(window, Key.Up, PhysicalKey.ArrowUp);
                    return (Label(onOpen), ringOnOpen, Label(first), ringAfterFirst, second, Label(window.FocusManager?.GetFocusedElement()));
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.OnOpen.Should().Be("Play");
        result.RingOnOpen.Should().BeFalse("no key has been pressed yet");
        result.FirstDown.Should().Be("Play", "the first key shows the ring where the focus already is");
        result.RingAfterFirst.Should().BeTrue();
        result.SecondDown.Should().Be("High Scores", "the arrow keys move by position");
        result.ThenUp.Should().Be("Play");
    }

    /// <summary>
    /// A page of text has nothing in it to focus: the arrows and the page keys still read it to its end and back.
    /// </summary>
    /// <param name="screenId">The screen.</param>
    /// <param name="scrollerName">The page's scroller.</param>
    /// <returns>A task.</returns>
    [Theory(Timeout = 60_000)]
    [InlineData("10-how-to-play", "GuideScroller")]
    [InlineData("11c-about-licenses", "NoticesScroller")]
    public async Task APageOfText_ScrollsFromTheKeyboard(string screenId, string scrollerName)
    {
        (double Down, double Page, double Up, double End, double Home, double Furthest, string? Focused) result = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == screenId).Create(ThemeVariant.Light);
                (MainWindow window, _) = ShowInMainWindow(view);
                try
                {
                    RenderHost.Pump(4);
                    ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window, s => s.Name == scrollerName);

                    // The first arrow only shows where the focus is: on Back, with nothing under it.
                    Press(window, Key.Down, PhysicalKey.ArrowDown);
                    Press(window, Key.Down, PhysicalKey.ArrowDown);
                    double down = scroller.Offset.Y;
                    string? focused = Label(window.FocusManager?.GetFocusedElement());
                    Press(window, Key.PageDown, PhysicalKey.PageDown);
                    double page = scroller.Offset.Y;
                    Press(window, Key.PageUp, PhysicalKey.PageUp);
                    double up = scroller.Offset.Y;
                    Press(window, Key.End, PhysicalKey.End);
                    RenderHost.Pump(4);
                    double end = scroller.Offset.Y;
                    double furthest = scroller.Extent.Height - scroller.Viewport.Height;
                    Press(window, Key.Home, PhysicalKey.Home);
                    return (down, page, up, end, scroller.Offset.Y, furthest, focused);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Focused.Should().Be("Back to Menu");
        result.Down.Should().BePositive("there is nothing further down to focus, so the arrow scrolls");
        result.Page.Should().BeGreaterThan(result.Down);
        result.Up.Should().BeLessThan(result.Page);
        result.End.Should().BeGreaterThanOrEqualTo(result.Page).And.BeApproximately(result.Furthest, result.Furthest * 0.2, "a page drawn as it comes into view only estimates its length");
        result.Home.Should().Be(0);
    }

    [Fact(Timeout = 60_000)]
    public async Task OnThePlayHub_EscapeClosesTheScapePickerFirst_ThenGoesBack()
    {
        (bool PickerOpen, bool OpenAfterFirst, int BackAfterFirst, int BackAfterSecond) result = await RenderHost.Session.Dispatch(
            () =>
            {
                var navigation = new Mock<INavigationService>();
                PlayViewModel hub = Screens.Play(GameSetup.Tournament(Core.Models.GameMode.Standard), navigation: navigation.Object);
                var view = new Views.PlayView { DataContext = hub };
                (MainWindow window, _) = ShowInMainWindow(view, navigation);
                try
                {
                    RenderHost.Pump(4);
                    hub.TournamentScape.OpenCommand.Execute(null);
                    RenderHost.Pump(4);
                    bool open = hub.IsPickerOpen;

                    Press(window, Key.Escape, PhysicalKey.Escape);
                    bool openAfterFirst = hub.IsPickerOpen;
                    int backAfterFirst = navigation.Invocations.Count(i => i.Method.Name == nameof(INavigationService.NavigateTo));

                    Press(window, Key.Escape, PhysicalKey.Escape);
                    return (open, openAfterFirst, backAfterFirst, navigation.Invocations.Count(i => i.Method.Name == nameof(INavigationService.NavigateTo)));
                }
                finally
                {
                    window.Close();
                    hub.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        result.PickerOpen.Should().BeTrue();
        result.OpenAfterFirst.Should().BeFalse("Escape closes the picker on top first");
        result.BackAfterFirst.Should().Be(0);
        result.BackAfterSecond.Should().Be(1, "then Escape goes back");
    }

    [Fact(Timeout = 60_000)]
    public async Task InAClassicRound_EscapePauses_AndOnThePauseItResumes()
    {
        (bool PausedAfterFirst, string? FocusedOnPause, bool PausedAfterSecond) result = await RenderHost.Session.Dispatch(
            () =>
            {
                GameViewModel round = Screens.Game(paused: false);
                var view = new Views.GameView { DataContext = round };
                (MainWindow window, _) = ShowInMainWindow(view);
                try
                {
                    RenderHost.Pump(4);
                    Press(window, Key.Escape, PhysicalKey.Escape);
                    RenderHost.Pump(4);
                    bool paused = round.IsPaused;
                    string? focused = Label(window.FocusManager?.GetFocusedElement());

                    Press(window, Key.Escape, PhysicalKey.Escape);
                    return (paused, focused, round.IsPaused);
                }
                finally
                {
                    window.Close();
                    round.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        result.PausedAfterFirst.Should().BeTrue();
        result.FocusedOnPause.Should().Be("Resume", "the pause opens with Resume focused");
        result.PausedAfterSecond.Should().BeFalse();
    }

    private static (MainWindow Window, Mock<INavigationService> Navigation) ShowInMainWindow(Control view, Mock<INavigationService>? navigation = null)
    {
        navigation ??= new Mock<INavigationService>();
        navigation.SetupGet(n => n.CurrentViewModel).Returns(view.DataContext as ViewModelBase);
        var toasts = new ToastService(new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock }.Object);
        var window = new MainWindow(navigation.Object, toasts, NullFxService.Instance, new FxBroadcaster(new FxService())) { Width = 1280, Height = 800 };
        window.FindControl<ContentControl>("ContentArea")!.Content = view;
        RenderHost.Show(window, ThemeVariant.Light);
        RenderHost.SettleUntilStill(window, Screens.SettleTime);
        return (window, navigation);
    }

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        RenderHost.Pump(3);
    }

    private static string? Label(IInputElement? element) => element is Button { Content: string text } ? text : element?.GetType().Name;

    private static bool ShowsRing(IInputElement? element) => element is Button button && button.Classes.Contains(":focus-visible");
}
