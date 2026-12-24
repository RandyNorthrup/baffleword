// <copyright file="GameFxScene.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using Moq;
using SkiaSharp;

/// <summary>
/// A real <see cref="GameView"/> with both effect layers, wired the way the app wires it: one effects service the
/// view model raises events on, its broadcaster provided to the window, and the layers warmed up after load.
/// </summary>
internal sealed class GameFxScene : IDisposable
{
    /// <summary>The frame time the scene sleeps between forced render ticks, so effects advance in real time.</summary>
    public static readonly TimeSpan FrameTime = TimeSpan.FromMilliseconds(16);

    /// <summary>
    /// One frame of a scene on a stepped clock: one effects step (1/60 s), rounded up to whole ticks so every stepped
    /// frame runs exactly one step.
    /// </summary>
    public static readonly TimeSpan SteppedFrame = TimeSpan.FromTicks((long)Math.Ceiling(FxClock.StepSeconds * TimeSpan.TicksPerSecond));

    // The longest a stepped frame may take to render before the scene gives up on it.
    private static readonly TimeSpan _stepTimeout = TimeSpan.FromSeconds(10);

    private GameFxScene(ThemeVariant theme, bool reducedMotion, GameSetup? setup, double width, double height, bool steppedClock)
    {
        Effects = new FxService();
        Broadcaster = new FxBroadcaster(Effects);
        Effects.SetReducedMotion(reducedMotion);
        ViewModel = Screens.NewGame(Effects, out Mock<IGameEngine> engine, setup);
        Engine = engine;
        View = new GameView { DataContext = ViewModel };
        Window = new Window { Width = width, Height = height, Content = View, RequestedThemeVariant = theme };
        FxScope.SetBroadcaster(Window, Broadcaster);
        if (steppedClock)
        {
            Clock = new SteppedClock();
            FxLayer.SetTimeProvider(Window, Clock);
        }

        Window.Bind(Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, Window.GetResourceObservable("PageBackgroundGradient"));
        Window.Show();
        RenderHost.Pump();
        Underlay = View.FindControl<FxLayer>("UnderlayFx")!;
        Overlay = View.FindControl<FxLayer>("OverlayFx")!;
        BoardGrid = View.FindControl<ItemsControl>("BoardGrid")!;
        LetterGrid = View.FindControl<ItemsControl>("LetterGrid")!;
    }

    public FxService Effects { get; }

    public FxBroadcaster Broadcaster { get; }

    public GameViewModel ViewModel { get; }

    public Mock<IGameEngine> Engine { get; }

    public GameView View { get; }

    public Window Window { get; }

    public FxLayer Underlay { get; }

    public FxLayer Overlay { get; }

    public ItemsControl BoardGrid { get; }

    public ItemsControl LetterGrid { get; }

    /// <summary>
    /// Gets the clock the board's effects and motion run on when the scene was shown on a stepped clock (see
    /// <see cref="Step"/>), or <see langword="null"/> when they run in real time.
    /// </summary>
    public SteppedClock? Clock { get; }

    /// <summary>
    /// Shows a fresh round and waits until the board layout is published and both layers have warmed up.
    /// </summary>
    /// <param name="theme">The theme variant.</param>
    /// <param name="reducedMotion">Whether reduced motion is on before the board appears.</param>
    /// <param name="setup">The round's setup; Standard Tournament by default.</param>
    /// <param name="width">The window client width.</param>
    /// <param name="height">The window client height.</param>
    /// <param name="steppedClock">
    /// Whether the board's effects and motion run on a <see cref="SteppedClock"/>, moved only by <see cref="Step"/>,
    /// instead of in real time.
    /// </param>
    /// <returns>The scene; dispose it to close the window.</returns>
    public static GameFxScene Show(ThemeVariant theme, bool reducedMotion = false, GameSetup? setup = null, double width = 900, double height = 700, bool steppedClock = false)
    {
        var scene = new GameFxScene(theme, reducedMotion, setup, width, height, steppedClock);
        RenderHost.PumpUntil(
            () => scene.Effects.BoardLayout.Tiles.Length == 16
                && scene.Underlay.Diagnostics.LastWarmup is not null
                && scene.Overlay.Diagnostics.LastWarmup is not null,
            "the board layout and the effect layers' warm-up");
        return scene;
    }

    /// <summary>
    /// Decodes a captured frame for pixel inspection.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The decoded bitmap.</returns>
    public static SKBitmap Decode(Bitmap frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    /// <summary>
    /// Gets a tile's current translate and scale transforms (the juice).
    /// </summary>
    /// <param name="visual">The tile face or letter slot.</param>
    /// <returns>The translate and scale transforms.</returns>
    public static (TranslateTransform Translate, ScaleTransform Scale) Juice(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        var group = (TransformGroup)visual.RenderTransform!;
        return (group.Children.OfType<TranslateTransform>().Single(), group.Children.OfType<ScaleTransform>().Single());
    }

    /// <summary>
    /// Runs render ticks in real time, so the effects and animations advance.
    /// </summary>
    /// <param name="frames">The number of frames.</param>
    public static void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Thread.Sleep(FrameTime);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>
    /// Runs render ticks until at least <paramref name="duration"/> of real time has passed.
    /// </summary>
    /// <param name="duration">The real time to run for.</param>
    public static void RunFor(TimeSpan duration)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            Run(1);
        }
        while (clock.Elapsed < duration);
    }

    /// <summary>
    /// Renders a frame of a window whose effects and motion run on a stepped clock, at the clock's time, without moving
    /// it: first the UI's animation frame (the motion), then the compositor's (the effects). Avalonia schedules UI
    /// animation frames itself (once the compositor has taken the last frame, or on its own frame timer), so this waits
    /// until that frame has run, not for a fixed time. However long it takes, the frame shows the clock's moment.
    /// </summary>
    /// <param name="window">The window.</param>
    public static void RenderFrame(TopLevel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        bool animated = false;
        window.RequestAnimationFrame(_ => animated = true);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        var spinner = default(SpinWait);
        Dispatcher.UIThread.RunJobs();
        while (!animated)
        {
            if (waited.Elapsed > _stepTimeout)
            {
                throw new TimeoutException("Avalonia ran no animation frame for a stepped frame.");
            }

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            spinner.SpinOnce();
            Dispatcher.UIThread.RunJobs();
        }

        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Renders frames of a scene shown on a stepped clock: each moves the clock one effects step and renders it (see
    /// <see cref="RenderNow"/>), so the effects and the board's motion reach exactly the same moments at any machine
    /// speed.
    /// </summary>
    /// <param name="frames">The number of frames.</param>
    public void Step(int frames)
    {
        SteppedClock clock = Clock ?? throw new InvalidOperationException("The scene was not shown on a stepped clock.");
        for (int i = 0; i < frames; i++)
        {
            clock.Advance(SteppedFrame);
            RenderNow();
        }
    }

    /// <summary>
    /// Renders a frame of a scene shown on a stepped clock at the clock's time, without moving it (see
    /// <see cref="RenderFrame"/>): the tile motion, then the effects.
    /// </summary>
    public void RenderNow()
    {
        if (Clock is null)
        {
            throw new InvalidOperationException("The scene was not shown on a stepped clock.");
        }

        RenderFrame(Window);
    }

    /// <summary>
    /// Traces a path of tiles, as a drag would, without releasing it.
    /// </summary>
    /// <param name="path">The tiles as (row, column) pairs.</param>
    /// <param name="framesPerTile">Frames to run after each tile joins.</param>
    /// <param name="extend">Whether the path continues the drag in progress instead of starting a new one.</param>
    public void Trace(int[][] path, int framesPerTile = 0, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        for (int i = 0; i < path.Length; i++)
        {
            TileViewModel tile = ViewModel.Tiles.Single(t => t.Row == path[i][0] && t.Column == path[i][1]);
            if (i == 0 && !extend)
            {
                ViewModel.BeginDragSelection(tile);
            }
            else
            {
                ViewModel.ExtendDragSelection(tile);
            }

            Run(framesPerTile);
        }
    }

    /// <summary>
    /// Captures the current frame.
    /// </summary>
    /// <returns>The decoded frame.</returns>
    public SKBitmap Capture()
    {
        RenderHost.Pump(1);
        using Bitmap frame = Window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return Decode(frame);
    }

    /// <summary>
    /// Gets a tile's face (the look's tile frame) by row-major index.
    /// </summary>
    /// <param name="index">The tile index.</param>
    /// <returns>The face frame.</returns>
    public NineSliceFrame Face(int index) =>
        (NineSliceFrame)((Avalonia.Controls.Presenters.ContentPresenter)BoardGrid.ContainerFromIndex(index)!).Child!;

    /// <summary>
    /// Gets the color a tile's face shows behind its letter (see <see cref="TileFaces"/>).
    /// </summary>
    /// <param name="index">The tile index.</param>
    /// <returns>The color.</returns>
    public Color FaceColor(int index) => TileFaces.MiddleColors(Window, [Face(index)])[0];

    /// <summary>
    /// Gets a tile's letter by row-major index.
    /// </summary>
    /// <param name="index">The tile index.</param>
    /// <returns>The letter glyph.</returns>
    public TileGlyph Glyph(int index) => RenderHost.Find<TileGlyph>(
        ((Avalonia.Controls.Presenters.ContentPresenter)LetterGrid.ContainerFromIndex(index)!).Child!);

    /// <summary>
    /// Gets a tile's face rectangle in window pixels (the headless window renders at scale 1), taken through every
    /// transform above it: the board is drawn at its board scale.
    /// </summary>
    /// <param name="index">The tile index.</param>
    /// <returns>The rectangle.</returns>
    public Rect FaceInWindow(int index)
    {
        NineSliceFrame face = Face(index);
        Matrix transform = face.TransformToVisual(Window) ?? throw new InvalidOperationException("The tile is not in the window.");
        return new Rect(face.Bounds.Size).TransformToAABB(transform);
    }

    /// <summary>
    /// Removes the tiles' juice transforms, so the board juice has nothing to move. Headless, the UI frame loop is
    /// not paced by a display: a running hop renders its frames back to back and fast-forwards the clock past the
    /// first frames of an effect. Stills taken after this keep the effect frames on time (the juice has its own test).
    /// On a stepped clock the frames are on time anyway; there it keeps the tiles' own motion out of the pixels a test
    /// watches for an effect.
    /// </summary>
    public void HoldTilesStill()
    {
        for (int index = 0; index < ViewModel.Tiles.Count; index++)
        {
            Face(index).RenderTransform = null;
            ((Avalonia.Controls.Presenters.ContentPresenter)LetterGrid.ContainerFromIndex(index)!).Child!.RenderTransform = null;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Window.Close();
        ViewModel.Dispose();
        RenderHost.Pump(1);
    }
}
