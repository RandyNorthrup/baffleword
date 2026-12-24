// <copyright file="MainWindow.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App;

using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Baffleword.App.Behaviors;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// Main application window that hosts the navigation frame, the achievement toasts and the effects layer above them.
/// It provides the app's <see cref="FxBroadcaster"/> to every view below it (see <see cref="FxScope"/>).
/// </summary>
/// <remarks>
/// The window also owns what belongs to the whole game rather than one screen: the display mode and the windowed bounds
/// (restored by <see cref="PrepareToShow"/> before it first shows, toggled by F11 and Alt+Enter), the UI scale every
/// screen is laid out at, the splash while the game loads, Escape when nothing on screen took it, and the pause of a
/// timed round when the window deactivates or is minimized.
/// </remarks>
public sealed partial class MainWindow : Window
{
    // The cross-fade between screens: 180 ms, inside the 150 to 200 ms the plan sets for it.
    private const int CrossFadeMilliseconds = 180;

    private static readonly CrossFade _crossFade = new(TimeSpan.FromMilliseconds(CrossFadeMilliseconds));
    private static readonly CrossFade _sceneChange = new(TimeSpan.FromMilliseconds(16));

    private static readonly TimeSpan _toastLifetime = TimeSpan.FromSeconds(5);

    // The slide-in takes 0.35 s (Border.toast in AppStyles): the sparkle fires as the toast lands. A still toast
    // (reduced motion) is already in place, so its sparkle only waits for the toast to be laid out.
    private static readonly TimeSpan _sparkleDelay = TimeSpan.FromMilliseconds(260);
    private static readonly TimeSpan _stillSparkleDelay = TimeSpan.FromMilliseconds(60);

    // A moved or resized window is saved once the player lets go of it, not on every step.
    private static readonly TimeSpan _boundsSaveDelay = TimeSpan.FromMilliseconds(500);

    // How long a closing game waits for a ranked score to arrive, and for its saves when the computer shuts down.
    private static readonly TimeSpan _deliveryPatience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _shutdownPatience = TimeSpan.FromSeconds(4);

    // How long start-up waits for the window's first frame, which a slow graphics driver may take a second or two over.
    private static readonly TimeSpan _firstFramePatience = TimeSpan.FromSeconds(5);

    private readonly INavigationService? _navigation;
    private readonly IToastService? _toastService;
    private readonly IFxService? _effects;
    private readonly FxBroadcaster? _broadcaster;
    private readonly IDisplaySettings? _display;
    private readonly Services.Online.OnlineService? _online;
    private readonly List<IDisposable> _effectMemberships = [];
    private readonly DispatcherTimer _boundsTimer;
    private WindowBounds? _windowedBounds;
    private bool _applyingMode;
    private Task? _exitSave;
    private bool _closeScheduled;
    private Bitmap? _splash;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        ToastFx.EngineOptions = FxLayerRole.Toast.CreateEngineOptions(warmupOnFirstFrame: true);
        if (Resources.TryGetValue("ToastTemplate", out object? template) && template is IDataTemplate toastTemplate)
        {
            ToastContainer.ItemTemplate = new MotionAwareTemplate(toastTemplate, () => _broadcaster?.ReducedMotion ?? false);
        }

        _boundsTimer = new DispatcherTimer { Interval = _boundsSaveDelay };
        _boundsTimer.Tick += OnBoundsTimerTick;

        // Keys first see the window (F11, Alt+Enter, the keyboard's focus ring); Escape last, when nothing took it.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble);
        AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Deactivated += OnDeactivated;
        Activated += OnActivated;
        PositionChanged += OnPositionChanged;
        ContentArea.PropertyChanged += OnContentAreaPropertyChanged;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="toastService">The toast notification service.</param>
    /// <param name="effects">The effects service, used for the sparkle over a new toast.</param>
    /// <param name="broadcaster">The app's effect stream, provided to every view below the window.</param>
    /// <param name="sprites">The Arcade's shared sprite sheets, provided to every view below the window.</param>
    /// <param name="display">The display settings the window follows; without them it keeps its own size and scale.</param>
    /// <param name="errors">The error banner shown over every screen.</param>
    /// <param name="online">Online play, whose last score gets a moment to arrive as the game closes.</param>
    public MainWindow(INavigationService navigation, IToastService toastService, IFxService effects, FxBroadcaster broadcaster, SpriteLibrary? sprites = null, IDisplaySettings? display = null, ViewModels.ErrorBannerViewModel? errors = null, Services.Online.OnlineService? online = null)
        : this()
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
        _display = display;
        _online = online;

        FxScope.SetBroadcaster(this, broadcaster);
        ArcadeScope.SetSprites(this, sprites);
        _navigation.NavigationChanged += OnNavigationChanged;
        _toastService.Toasts.CollectionChanged += OnToastsChanged;
        ToastContainer.ItemsSource = _toastService.Toasts;
        ErrorBanner.DataContext = errors;
        ErrorBanner.IsVisible = errors is not null;
        _display?.Changed += OnDisplayChanged;
    }

    /// <summary>
    /// Gets how long one screen takes to cross-fade into the next.
    /// </summary>
    internal static TimeSpan CrossFadeDuration => TimeSpan.FromMilliseconds(CrossFadeMilliseconds);

    /// <summary>
    /// Gets the bounds the window last had in <see cref="DisplayMode.Windowed"/> this run, for diagnostics and tests.
    /// </summary>
    internal WindowBounds? WindowedBounds => _windowedBounds;

    /// <summary>
    /// Puts the window where and how the player left it, before it first shows: the windowed bounds placed on a
    /// connected screen (or, the first time, at 80% of the primary work area, centered), the display mode and the UI size.
    /// </summary>
    public void PrepareToShow()
    {
        if (_display is null)
        {
            return;
        }

        List<ScreenArea> screens = Screens?.All.Select(screen => new ScreenArea(screen.WorkingArea, screen.Scaling, screen.IsPrimary)).ToList() ?? [];
        WindowBounds bounds = WindowPlacement.Place(_display.WindowedBounds, screens, new Size(MinWidth, MinHeight));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = new PixelPoint(bounds.X, bounds.Y);
        Width = bounds.Width;
        Height = bounds.Height;
        _windowedBounds = bounds;
        ApplyDisplay();
    }

    /// <summary>
    /// Waits until the window, shown just now, has drawn its first frame. Where nothing draws (a locked session, say) the
    /// wait gives up after a moment, so start-up always goes on.
    /// </summary>
    /// <returns>A task that completes once the first frame is on the screen.</returns>
    public async Task WaitForFirstFrameAsync()
    {
        if (ElementComposition.GetElementVisual(this)?.Compositor is { } compositor)
        {
            await Task.WhenAny(compositor.RequestCompositionBatchCommitAsync().Rendered, Task.Delay(_firstFramePatience)).ConfigureAwait(true);
        }

        RefreshIcon();
    }

    /// <summary>Flushes the live game and window before desktop shutdown.</summary>
    /// <returns>The shared shutdown operation.</returns>
    public Task PrepareExitAsync() => _exitSave ??= SaveForExitAsync();

    /// <summary>
    /// Shows the logo on the page gradient until the first screen replaces it. The window owns the picture from here
    /// on and releases it when the splash goes.
    /// </summary>
    /// <param name="logo">The logo.</param>
    public void ShowSplash(Bitmap logo)
    {
        ArgumentNullException.ThrowIfNull(logo);
        if (ContentArea.Content is not null)
        {
            logo.Dispose();
            return;
        }

        _splash?.Dispose();
        _splash = logo;
        Splash.Source = logo;
        Splash.IsVisible = true;
    }

    /// <summary>
    /// Saves where the window sits in <see cref="DisplayMode.Windowed"/>, as it is now or as it last was, so the next
    /// start opens there.
    /// </summary>
    /// <returns>A task that completes once the bounds are saved.</returns>
    public async Task SaveWindowStateAsync()
    {
        _boundsTimer.Stop();
        TrackWindowedBounds();
        if (_display is not null && _windowedBounds is { } bounds)
        {
            await _display.SaveWindowedBoundsAsync(bounds).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Gets the transition from one screen to the next: a cross-fade of <see cref="CrossFadeDuration"/>, or none under
    /// reduced motion, when the next screen simply replaces the last.
    /// </summary>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>The transition, or <see langword="null"/> for an instant swap.</returns>
    internal static IPageTransition? TransitionFor(bool reducedMotion) => reducedMotion ? null : _crossFade;

    /// <inheritdoc/>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (_broadcaster is not null && _effectMemberships.Count == 0)
        {
            _effectMemberships.Add(_broadcaster.Join(ToastFx, FxLayerRole.Toast));
        }
    }

    /// <inheritdoc/>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        foreach (IDisposable membership in _effectMemberships)
        {
            membership.Dispose();
        }

        _effectMemberships.Clear();
        base.OnUnloaded(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            OnWindowStateChanged(change.GetNewValue<WindowState>());
            if (change.GetOldValue<WindowState>() == WindowState.FullScreen)
            {
                Dispatcher.UIThread.Post(RefreshIcon, DispatcherPriority.Background);
            }
        }
        else if (change.Property == ClientSizeProperty)
        {
            OnWindowedBoundsMoved();
        }
    }

    /// <inheritdoc/>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        Task saved = PrepareExitAsync();
        if (!saved.IsCompleted && e.CloseReason == WindowCloseReason.OSShutdown)
        {
            // Holding the close back would stop the player's computer from shutting down: the save finishes here instead,
            // in the moment the system allows.
            var saving = new DispatcherFrame();
            _ = Task.WhenAny(saved, Task.Delay(_shutdownPatience)).ContinueWith(_ => saving.Continue = false, TaskScheduler.Default);
            Dispatcher.UIThread.PushFrame(saving);
            return;
        }

        if (!saved.IsCompleted)
        {
            e.Cancel = true;
            if (!_closeScheduled)
            {
                _closeScheduled = true;
                _ = CloseAfterSaveAsync(saved);
            }
        }
    }

    private static bool IsNavigationKey(Key key) => key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Tab;

    private static WindowState StateFor(DisplayMode mode) => mode switch
    {
        DisplayMode.Fullscreen => WindowState.FullScreen,
        DisplayMode.Maximised => WindowState.Maximized,
        _ => WindowState.Normal,
    };

    private async Task CloseAfterSaveAsync(Task saved)
    {
        await saved.ConfigureAwait(true);
        Close();
    }

    private async Task SaveForExitAsync()
    {
        try
        {
            await (_navigation?.FlushForExitAsync() ?? Task.CompletedTask).ConfigureAwait(true);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Serilog.Log.Warning(error, "Could not flush the game during shutdown");
        }

        await SaveQuietlyAsync().ConfigureAwait(true);
        if (_online is { IsDelivering: true })
        {
            // Everything is saved here. The window goes at once, and the score on its way gets a few seconds to arrive.
            Hide();
            await _online.SettleAsync(_deliveryPatience).ConfigureAwait(true);
        }
    }

    private async Task SaveQuietlyAsync()
    {
        try
        {
            await SaveWindowStateAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Serilog.Log.Warning(ex, "Could not save the window bounds");
        }
    }

    private async Task ChangeDisplayAsync(Func<IDisplaySettings, Task> change)
    {
        if (_display is null)
        {
            return;
        }

        try
        {
            await change(_display).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Serilog.Log.Warning(ex, "Could not save the display mode");
        }
    }

    private void ApplyDisplay()
    {
        if (_display is null)
        {
            return;
        }

        _applyingMode = true;
        try
        {
            WindowState = StateFor(_display.Mode);
        }
        finally
        {
            _applyingMode = false;
        }

        ScaleHost.UiSize = _display.UiSize;
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => ApplyDisplay();

    // Windows reads the icon for the taskbar button and the title bar as it makes them, and a window opened fullscreen has
    // no title bar until it leaves: both kept a blank program's icon. Taken off and put back, the icon is read again.
    private void RefreshIcon()
    {
        WindowIcon? icon = Icon;
        Icon = null;
        Icon = icon;
    }

    // A state the player chose through the system (the maximize button, a snap, the system's fullscreen) becomes the
    // display mode; minimizing isn't a mode, and pauses a timed round instead.
    private void OnWindowStateChanged(WindowState state)
    {
        if (state == WindowState.Minimized)
        {
            PauseScreenWhenInactive();
            return;
        }

        if (_applyingMode || _display is null)
        {
            return;
        }

        DisplayMode mode = state switch
        {
            WindowState.FullScreen => DisplayMode.Fullscreen,
            WindowState.Maximized => DisplayMode.Maximised,
            _ => DisplayMode.Windowed,
        };
        if (mode != _display.Mode)
        {
            _ = ChangeDisplayAsync(display => display.SetModeAsync(mode));
        }
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e) => OnWindowedBoundsMoved();

    private void OnWindowedBoundsMoved()
    {
        if (TrackWindowedBounds())
        {
            _boundsTimer.Stop();
            _boundsTimer.Start();
        }
    }

    // Records the bounds while the window is a plain window; in fullscreen or maximized the last plain bounds stay.
    private bool TrackWindowedBounds()
    {
        if (!IsVisible || WindowState != WindowState.Normal || _display is not { Mode: DisplayMode.Windowed })
        {
            return false;
        }

        var bounds = new WindowBounds(Position.X, Position.Y, Math.Round(ClientSize.Width, 2), Math.Round(ClientSize.Height, 2));
        if (_windowedBounds == bounds)
        {
            return false;
        }

        _windowedBounds = bounds;
        return true;
    }

    private void OnBoundsTimerTick(object? sender, EventArgs e)
    {
        _boundsTimer.Stop();
        _ = SaveQuietlyAsync();
    }

    private void OnDeactivated(object? sender, EventArgs e) => PauseScreenWhenInactive();

    private void OnActivated(object? sender, EventArgs e) => (_navigation?.CurrentViewModel as IPausesWhenInactive)?.WindowActivated();

    private void PauseScreenWhenInactive() => (_navigation?.CurrentViewModel as IPausesWhenInactive)?.PauseWhenInactive();

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 || (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Alt))
        {
            e.Handled = true;
            _ = ChangeDisplayAsync(display => display.ToggleFullscreenAsync());
            return;
        }

        bool usedKeyboard = InitialFocus.GetUsesKeyboard(this);
        InitialFocus.SetUsesKeyboard(this, true);

        // After the pointer, a screen's primary control has the focus without the ring: the first arrow or Tab shows the
        // ring where the focus is, instead of moving it somewhere the player can't see it start from.
        if (!usedKeyboard && IsNavigationKey(e.Key) && FocusManager?.GetFocusedElement() is Control focused
            && focused.IsEffectivelyVisible && focused != this)
        {
            // Avalonia shows the ring when an element gains the focus from a key, so the focus is let go and taken back.
            FocusManager.Focus(null);
            focused.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e) => InitialFocus.SetUsesKeyboard(this, false);

    // Escape that nothing on screen handled (no dialog, overlay or picker took it) goes to the screen showing, and so do
    // the keys that scroll it.
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key != Key.Escape)
        {
            e.Handled = ScreenScrollKeys.TryScroll(this, e.Key);
            return;
        }

        if (_navigation?.CurrentViewModel is IEscapeHandler screen && screen.HandleEscape())
        {
            e.Handled = true;
        }
    }

    private void OnArcadeStageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ArcadeGameViewModel.IsTrophyStage) && sender is ArcadeGameViewModel game)
        {
            PositionToasts(game.IsTrophyStage);
        }
    }

    private void OnContentAreaPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ContentControl.ContentProperty)
        {
            return;
        }

        object? previous = e.OldValue is Control oldView ? oldView.DataContext : e.OldValue;
        if (previous is ArcadeGameViewModel oldGame)
        {
            oldGame.PropertyChanged -= OnArcadeStageChanged;
        }

        object? page = e.NewValue is Control view ? view.DataContext : e.NewValue;
        if (page is ArcadeGameViewModel game)
        {
            game.PropertyChanged += OnArcadeStageChanged;
        }

        PositionToasts(page is RoundResultsViewModel or MathGameViewModel or ArcadeGameViewModel { IsTrophyStage: true });
        if (e.NewValue is not null && Splash.IsVisible)
        {
            Splash.IsVisible = false;
            Splash.Source = null;
            _splash?.Dispose();
            _splash = null;
        }
    }

    private void PositionToasts(bool hasFooter) => ToastContainer.Margin = new Thickness(0, 0, 16, hasFooter ? 84 : 16);

    private void OnNavigationChanged(object? sender, EventArgs e)
    {
        ViewModelBase? next = _navigation?.CurrentViewModel;
        IPageTransition? fade = ContentArea.Content is null ? null : TransitionFor(_broadcaster?.ReducedMotion == true);
        if (fade is not null && (next is ArcadeGameViewModel or GameViewModel or MathGameViewModel || ContentArea.Content is ArcadeGameViewModel or GameViewModel or MathGameViewModel))
        {
            // A new board replaces the room's artwork. Finish the presenter transition in one frame.
            fade = _sceneChange;
        }

        ContentArea.PageTransition = fade;
        ContentArea.Content = next;
    }

    private void OnToastsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || e.NewItems is null)
        {
            return;
        }

        TimeSpan sparkleDelay = _broadcaster?.ReducedMotion == true ? _stillSparkleDelay : _sparkleDelay;
        foreach (Achievement achievement in e.NewItems.OfType<Achievement>())
        {
            DispatcherTimer.RunOnce(() => _toastService?.Dismiss(achievement), _toastLifetime);
            DispatcherTimer.RunOnce(() => SparkleOver(achievement), sparkleDelay);
        }
    }

    private void SparkleOver(Achievement achievement)
    {
        if (_effects is null || ToastContainer.ContainerFromItem(achievement) is not { } container)
        {
            return;
        }

        Image? badge = container.GetVisualDescendants().OfType<Image>().FirstOrDefault(image => image.Classes.Contains("badge"));
        if (badge is null || badge.Bounds.Width <= 0)
        {
            return;
        }

        Point? center = badge.TranslatePoint(new Point(badge.Bounds.Width / 2, badge.Bounds.Height / 2), ToastFx);
        if (center is { } point)
        {
            _effects.AchievementSparkle(new FxPoint((float)point.X, (float)point.Y));
        }
    }
}
