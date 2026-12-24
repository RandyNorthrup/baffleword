// <copyright file="MainWindowRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Audio;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The main window's own jobs, in the real window (the display mode and the windowed bounds restored before
/// it shows, F11 and Alt+Enter; minimizing or deactivating tells the screen showing; Escape
/// that nothing on screen took goes to the screen, and only then; the splash until the first screen).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class MainWindowRenderTests
{
    [Theory]
    [InlineData(800, 600)]
    [InlineData(1280, 800)]
    public async Task ResultNotificationsLeaveTheActionButtonsVisible(int width, int height)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var view = new RoundResultsView { DataContext = Screens.Results() };
                var (window, toast) = ToastCapture.ShowToastOver(view, ThemeVariant.Dark, width, height);
                try
                {
                    var actions = view.FindControl<WrapPanel>("ResultsActions")!;
                    double toastBottom = toast.TranslatePoint(new Point(0, toast.Bounds.Height), window)!.Value.Y;
                    toastBottom.Should().BeLessThan(actions.TranslatePoint(default, window)!.Value.Y);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FirstRun_ShowsTheWindowFullscreen_AndF11AndAltEnterToggleIt_KeepingTheMode()
    {
        (WindowState First, WindowState AfterF11, string? StoredAfterF11, WindowState AfterAltEnter, string? Stored) result = await RenderHost.Session.Dispatch(
            async () =>
            {
                var store = new MemorySettings();
                var display = new DisplaySettings(store, NullLogger<DisplaySettings>.Instance);
                await display.LoadAsync();
                (MainWindow window, _) = Create(display, current: null);
                try
                {
                    window.PrepareToShow();
                    RenderHost.Show(window, ThemeVariant.Light);
                    WindowState first = window.WindowState;

                    Press(window, Key.F11, RawInputModifiers.None, PhysicalKey.F11);
                    WindowState afterF11 = window.WindowState;
                    string? storedAfterF11 = await store.GetAsync(DisplaySettings.ModeKey);

                    Press(window, Key.Enter, RawInputModifiers.Alt, PhysicalKey.Enter);
                    return (first, afterF11, storedAfterF11, window.WindowState, await store.GetAsync(DisplaySettings.ModeKey));
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.First.Should().Be(WindowState.FullScreen, "borderless fullscreen is the first-run mode");
        result.AfterF11.Should().Be(WindowState.Normal);
        result.StoredAfterF11.Should().Be("Windowed");
        result.AfterAltEnter.Should().Be(WindowState.FullScreen);
        result.Stored.Should().Be("Fullscreen", "the toggled mode is kept");
    }

    [Fact]
    public async Task TheStoredModeAndBounds_AreInPlaceBeforeTheWindowShows_AndAMovedWindowIsSavedOnClose()
    {
        (bool VisibleWhenPrepared, WindowState State, PixelPoint Position, double Width, double Height, string? Stored) result = await RenderHost.Session.Dispatch(
            async () =>
            {
                var store = new MemorySettings();
                await store.SetAsync(DisplaySettings.ModeKey, "Windowed");
                await store.SetAsync(DisplaySettings.WindowKey, "40,30,1000,700");
                var display = new DisplaySettings(store, NullLogger<DisplaySettings>.Instance);
                await display.LoadAsync();
                (MainWindow window, _) = Create(display, current: null);

                window.PrepareToShow();
                bool visible = window.IsVisible;
                WindowState state = window.WindowState;
                PixelPoint position = window.Position;
                (double width, double height) = (window.Width, window.Height);

                RenderHost.Show(window, ThemeVariant.Dark);
                window.Position = new PixelPoint(60, 50);
                window.Width = 1100;
                window.Height = 720;
                RenderHost.Pump();
                window.Close();
                RenderHost.Pump();
                return (visible, state, position, width, height, await store.GetAsync(DisplaySettings.WindowKey));
            },
            TestContext.Current.CancellationToken);

        result.VisibleWhenPrepared.Should().BeFalse("the window is placed before it first shows");
        result.State.Should().Be(WindowState.Normal);
        (result.Position, result.Width, result.Height).Should().Be((new PixelPoint(40, 30), 1000d, 700d));
        result.Stored.Should().Be("60,50,1100,720", "the bounds the player left the window at are kept");
    }

    [Fact]
    public async Task MinimisingOrLosingTheWindow_TellsTheScreenShowing()
    {
        (int AfterMinimise, int AfterDeactivate) result = await RenderHost.Session.Dispatch(
            () =>
            {
                var screen = new PausingScreen();
                (MainWindow window, _) = Create(display: null, current: screen);
                try
                {
                    RenderHost.Show(window, ThemeVariant.Light);
                    window.WindowState = WindowState.Minimized;
                    RenderHost.Pump();
                    int afterMinimise = screen.Pauses;

                    // The headless platform has no other app to switch to: the window hears what the system tells it
                    // when the player switches away (Alt+Tab, a notification, the Steam overlay).
                    window.WindowState = WindowState.Normal;
                    RenderHost.Pump();
                    Deactivate(window);
                    RenderHost.Pump();
                    return (afterMinimise, screen.Pauses - afterMinimise);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.AfterMinimise.Should().Be(1, "minimizing pauses a timed round");
        result.AfterDeactivate.Should().Be(1, "losing the focus to another app pauses it too");
    }

    [Fact]
    public async Task TheWindowComingBack_TellsTheScreenShowing()
    {
        int activations = await RenderHost.Session.Dispatch(
            () =>
            {
                var screen = new PausingScreen();
                (MainWindow window, _) = Create(display: null, current: screen);
                try
                {
                    RenderHost.Show(window, ThemeVariant.Light);
                    int before = screen.Activations;
                    Deactivate(window);
                    RenderHost.Pump();
                    Activate(window);
                    RenderHost.Pump();
                    return screen.Activations - before;
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        activations.Should().Be(1, "the screen hears that the player is back, so a pause still waiting to apply is dropped");
    }

    [Fact]
    public async Task Escape_GoesToTheScreen_OnlyWhenNothingOnTopOfItTookIt()
    {
        (int Unhandled, int UnderADialog) result = await RenderHost.Session.Dispatch(
            () =>
            {
                var screen = new EscapingScreen();
                (MainWindow window, _) = Create(display: null, current: screen);
                var button = new Button { Content = "Somewhere" };
                var dialog = new Border { Child = button };
                int dialogEscapes = 0;
                window.FindControl<ContentControl>("ContentArea")!.Content = dialog;
                try
                {
                    RenderHost.Show(window, ThemeVariant.Light);
                    button.Focus();
                    Press(window, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape);
                    int unhandled = screen.Escapes;

                    // A layer on top that answers Escape itself (as a dialog or the intro card will) keeps it.
                    dialog.KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(Key.Escape), Command = new RelayCommand(() => dialogEscapes++) });
                    Press(window, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape);
                    return (unhandled, screen.Escapes - unhandled + (dialogEscapes == 1 ? 0 : 100));
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Unhandled.Should().Be(1);
        result.UnderADialog.Should().Be(0, "the layer on top handled it, so the screen never saw it");
    }

    [Fact]
    public async Task TheSplash_ShowsTheLogo_UntilTheFirstScreenReplacesIt()
    {
        (bool ShownWithLogo, bool HiddenAfterScreen, bool SourceCleared) result = await RenderHost.Session.Dispatch(
            () =>
            {
                (MainWindow window, Mock<INavigationService> navigation) = Create(display: null, current: null);
                try
                {
                    RenderHost.Show(window, ThemeVariant.Light);
                    window.ShowSplash(new WriteableBitmap(new PixelSize(64, 32), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
                    RenderHost.Pump();
                    Image splash = window.FindControl<Image>("Splash")!;
                    bool shown = splash.IsEffectivelyVisible && splash.Source is not null;
                    RawFrame.Last(window).SavePng(Path.Combine("window", "splash-1280x800-light.png"));

                    navigation.SetupGet(n => n.CurrentViewModel).Returns(new EscapingScreen());
                    navigation.Raise(n => n.NavigationChanged += null, EventArgs.Empty);
                    RenderHost.Pump();

                    // A delayed splash decode may finish after the title screen is already visible.
                    window.ShowSplash(new WriteableBitmap(new PixelSize(64, 32), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
                    return (shown, !splash.IsVisible, splash.Source is null);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.ShownWithLogo.Should().BeTrue("the logo shows on the page gradient while the game loads");
        result.HiddenAfterScreen.Should().BeTrue();
        result.SourceCleared.Should().BeTrue("the splash lets its picture go");
    }

    [Fact]
    public async Task TheFirstFrame_ArrivesWithTheSplashInIt_AndTheWindowKeepsItsIcon()
    {
        (bool Arrived, bool SplashShows, bool SameIcon, bool SameIconAfterFullscreen) result = await RenderHost.Session.Dispatch(
            () =>
            {
                (MainWindow window, _) = Create(display: null, current: null);
                try
                {
                    WindowIcon? icon = window.Icon;
                    window.ShowSplash(new WriteableBitmap(new PixelSize(64, 32), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
                    window.Show();
                    Task frame = window.WaitForFirstFrameAsync();
                    RenderHost.PumpUntil(() => frame.IsCompleted, "the window's first frame");
                    bool shows = window.FindControl<Image>("Splash")!.IsEffectivelyVisible;
                    bool kept = icon is not null && ReferenceEquals(window.Icon, icon);

                    window.WindowState = WindowState.FullScreen;
                    RenderHost.Pump();
                    window.WindowState = WindowState.Normal;
                    RenderHost.Pump();
                    return (frame.IsCompletedSuccessfully, shows, kept, ReferenceEquals(window.Icon, icon));
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Should().Be((true, true, true, true), "start-up goes on once the splash is on the screen, and the refreshed icon is the game's");
    }

    private static (MainWindow Window, Mock<INavigationService> Navigation) Create(IDisplaySettings? display, ViewModelBase? current)
    {
        var navigation = new Mock<INavigationService>();
        navigation.SetupGet(n => n.CurrentViewModel).Returns(current);
        var toasts = new ToastService(new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock }.Object);
        var window = new MainWindow(navigation.Object, toasts, NullFxService.Instance, new FxBroadcaster(new FxService()), sprites: null, display) { Width = 1280, Height = 800 };
        return (window, navigation);
    }

    // What the platform does when the player switches to another app: it calls the window's deactivation callback. The
    // callback isn't public API, so the test reaches it the way the platform does, through the window's implementation.
    private static void Deactivate(Window window) => RaisePlatformCallback(window, "Deactivated");

    // What the platform does when the player comes back to the window.
    private static void Activate(Window window) => RaisePlatformCallback(window, "Activated");

    private static void RaisePlatformCallback(Window window, string name)
    {
        object impl = window.PlatformImpl ?? throw new InvalidOperationException("The window has no platform implementation.");
        System.Reflection.PropertyInfo callback = impl.GetType()
            .GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
            .Single(property => (property.Name == name || property.Name.EndsWith("." + name, StringComparison.Ordinal)) && property.PropertyType == typeof(Action));
        ((Action?)callback.GetValue(impl))?.Invoke();
    }

    private static void Press(Window window, Key key, RawInputModifiers modifiers, PhysicalKey physical)
    {
        window.KeyPress(key, modifiers, physical, null);
        window.KeyRelease(key, modifiers, physical, null);
        RenderHost.Pump();
    }

    private sealed class PausingScreen : ViewModelBase, IPausesWhenInactive
    {
        public int Pauses { get; private set; }

        public int Activations { get; private set; }

        public bool PauseWhenInactive()
        {
            Pauses++;
            return true;
        }

        public void WindowActivated() => Activations++;
    }

    private sealed class EscapingScreen : ViewModelBase, IEscapeHandler
    {
        public int Escapes { get; private set; }

        public bool HandleEscape()
        {
            Escapes++;
            return true;
        }
    }
}
