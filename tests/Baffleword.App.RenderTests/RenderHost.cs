// <copyright file="RenderHost.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Baffleword.App.Controls;
using Baffleword.App.Services;

/// <summary>
/// The shared headless Avalonia session and helpers for showing, pumping, inspecting and capturing
/// windows. Avalonia allows one application per process, so every render test uses this session.
/// </summary>
internal static class RenderHost
{
    /// <summary>
    /// Environment variable that redirects screen captures (for example to
    /// <c>artifacts/captures</c>); unset, captures go to the test output folder.
    /// </summary>
    public const string CaptureDirectoryVariable = "BAFFLEWORD_UI_CAPTURE_DIR";

    /// <summary>
    /// Gets the shared session.
    /// </summary>
    public static HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApp));

    /// <summary>
    /// Gets both theme variants, light first.
    /// </summary>
    public static IReadOnlyList<ThemeVariant> Themes { get; } = [ThemeVariant.Light, ThemeVariant.Dark];

    /// <summary>
    /// Gets the folder that receives screen captures.
    /// </summary>
    public static string CaptureDirectory
    {
        get
        {
            string? configured = Environment.GetEnvironmentVariable(CaptureDirectoryVariable);
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(AppContext.BaseDirectory, "ui-captures")
                : Path.GetFullPath(configured);
        }
    }

    /// <summary>
    /// Gets the repository root (the folder that contains Baffleword.sln).
    /// </summary>
    public static string RepositoryRoot
    {
        get
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found above " + AppContext.BaseDirectory);
        }
    }

    /// <summary>
    /// Gets the lower-case name of a theme variant for file names and messages.
    /// </summary>
    /// <param name="theme">The theme variant.</param>
    /// <returns>"light" or "dark".</returns>
    public static string Name(ThemeVariant theme) => theme == ThemeVariant.Dark ? "dark" : "light";

    /// <summary>
    /// Runs queued UI work and render ticks.
    /// </summary>
    /// <param name="ticks">The number of render ticks.</param>
    public static void Pump(int ticks = 3)
    {
        for (int i = 0; i < ticks; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Pumps the UI thread until <paramref name="condition"/> holds.
    /// </summary>
    /// <param name="condition">The condition to wait for.</param>
    /// <param name="what">A description for the timeout message.</param>
    /// <param name="timeout">The maximum wait; defaults to 10 seconds.</param>
    public static void PumpUntil(Func<bool> condition, string what, TimeSpan? timeout = null)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Timed out waiting for " + what);
            }

            Pump(1);
            Thread.Sleep(10);
        }
    }

    /// <summary>
    /// Renders frames in real time until nothing in a window is animating, or until <paramref name="maximum"/> has
    /// passed. Entrance animations and transitions run on Avalonia's own clock, which runs in real time headless: a
    /// screen that animates in is watched until every visual's opacity, transform, bounds and border brushes have held
    /// still for two frames running, and a still screen costs those two frames.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <param name="maximum">The longest wait, for an animation that never ends.</param>
    public static void SettleUntilStill(Window window, TimeSpan maximum)
    {
        ArgumentNullException.ThrowIfNull(window);
        const int StillFrames = 2;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int previous = AnimatedState(window);
        int still = 0;
        while (still < StillFrames && clock.Elapsed < maximum)
        {
            GameFxScene.Run(1);
            int current = AnimatedState(window);
            still = current == previous ? still + 1 : 0;
            previous = current;
        }
    }

    /// <summary>
    /// Shows <paramref name="content"/> in a new window using <paramref name="theme"/>, inside the game's UI scale host
    /// as the main window shows every screen: laid out at the UI scale for the window's size and drawn scaled
    /// (1 up to 800 px of height).
    /// </summary>
    /// <param name="content">The window content.</param>
    /// <param name="theme">The theme variant.</param>
    /// <param name="width">The client width.</param>
    /// <param name="height">The client height.</param>
    /// <param name="uiSize">The player's UI size; Auto by default.</param>
    /// <returns>The shown window.</returns>
    public static Window Show(Control content, ThemeVariant theme, double width = 900, double height = 700, UiSize uiSize = UiSize.Auto)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            Content = new UiScaleHost { Child = content, UiSize = uiSize },
            RequestedThemeVariant = theme,
        };
        window.Bind(TemplatedControl.BackgroundProperty, window.GetResourceObservable("PageBackgroundGradient"));
        window.Show();
        Pump();
        return window;
    }

    /// <summary>
    /// Shows an existing window using <paramref name="theme"/>.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="theme">The theme variant.</param>
    public static void Show(Window window, ThemeVariant theme)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.RequestedThemeVariant = theme;
        window.Show();
        Pump();
    }

    /// <summary>
    /// Gets the screen a window shows: the view inside its UI scale host (see <see cref="Show(Control, ThemeVariant, double, double, UiSize)"/>).
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The view.</returns>
    public static Control View(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return window.Content is UiScaleHost { Child: Control view } ? view : (Control)window.Content!;
    }

    /// <summary>
    /// Resolves a theme resource for an explicit variant from the application's theme dictionaries.
    /// </summary>
    /// <typeparam name="T">The expected resource type.</typeparam>
    /// <param name="key">The resource key.</param>
    /// <param name="theme">The theme variant.</param>
    /// <returns>The resource.</returns>
    public static T Resource<T>(string key, ThemeVariant theme)
    {
        if (Application.Current!.TryGetResource(key, theme, out object? value) && value is T typed)
        {
            return typed;
        }

        throw new KeyNotFoundException($"Theme resource '{key}' ({Name(theme)}) is missing or is not a {typeof(T).Name}.");
    }

    /// <summary>
    /// Gets the visual descendants of <paramref name="root"/> of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The visual type.</typeparam>
    /// <param name="root">The root visual.</param>
    /// <param name="predicate">An optional filter.</param>
    /// <returns>The matching descendants.</returns>
    public static List<T> FindAll<T>(Visual root, Func<T, bool>? predicate = null)
        where T : Visual =>
        root.GetVisualDescendants().OfType<T>().Where(v => predicate?.Invoke(v) ?? true).ToList();

    /// <summary>
    /// Gets the first visual descendant of <paramref name="root"/> of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The visual type.</typeparam>
    /// <param name="root">The root visual.</param>
    /// <param name="predicate">An optional filter.</param>
    /// <returns>The first match.</returns>
    public static T Find<T>(Visual root, Func<T, bool>? predicate = null)
        where T : Visual =>
        FindAll(root, predicate).FirstOrDefault()
        ?? throw new InvalidOperationException($"No {typeof(T).Name} matched in {root.GetType().Name}.");

    /// <summary>
    /// Renders the window and saves the frame as a PNG in <see cref="CaptureDirectory"/>.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="fileName">The PNG file name, optionally in a subfolder.</param>
    /// <returns>The saved file path.</returns>
    public static string SaveCapture(TopLevel window, string fileName)
    {
        Pump();
        using Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        string path = Path.Combine(CaptureDirectory, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        frame.Save(path, PngBitmapEncoderOptions.Default);
        return path;
    }

    /// <summary>
    /// Gets the colors a brush paints: its color for a solid brush, every stop for a gradient.
    /// </summary>
    /// <param name="brush">The brush.</param>
    /// <returns>The colors, with the brush opacity folded into alpha.</returns>
    public static IReadOnlyList<Color> Colors(IBrush brush)
    {
        ArgumentNullException.ThrowIfNull(brush);
        IEnumerable<Color> colors = brush switch
        {
            ISolidColorBrush solid => [solid.Color],
            IGradientBrush gradient => gradient.GradientStops.Select(stop => stop.Color),
            _ => throw new NotSupportedException($"Unsupported brush type {brush.GetType().Name}."),
        };

        return colors.Select(c => Color.FromArgb((byte)Math.Round(c.A * brush.Opacity), c.R, c.G, c.B)).ToList();
    }

    // A fingerprint of everything the app's animations and transitions move: two frames with the same one show the
    // window holding still.
    private static int AnimatedState(Window window)
    {
        var state = default(HashCode);
        foreach (Visual visual in window.GetVisualDescendants())
        {
            state.Add(visual.Opacity);
            state.Add(visual.Bounds);
            state.Add(visual.RenderTransform?.Value);
            if (visual is Border border)
            {
                state.Add(BrushState(border.Background));
                state.Add(BrushState(border.BorderBrush));
            }
        }

        return state.ToHashCode();
    }

    // A solid brush by its color (a transition paints a new brush every frame); any other by identity.
    private static int BrushState(IBrush? brush) => brush switch
    {
        null => 0,
        ISolidColorBrush solid => HashCode.Combine(solid.Color, solid.Opacity),
        _ => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(brush),
    };
}
