// <copyright file="HeadlessTestApp.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Headless;
using Avalonia.Logging;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Baffleword.App.Looks;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Minimal application that loads the real app styles and the shipped looks for headless Skia rendering, without the
/// production <see cref="App"/> start-up (database, audio and dictionary loading). Like the game, it shows the menu
/// look until a test asks for another. Its look service has every Arcade world reached and reads the seasons on a fixed
/// date with no season's window, so the scapes it offers are the same on every run.
/// </summary>
public sealed class HeadlessTestApp : Application
{
    /// <summary>
    /// Gets the look service the render tests share: the shipped catalog, real pictures, merged into this application's
    /// resources exactly as the game merges them.
    /// </summary>
    internal static LookService Looks { get; private set; } = null!;

    /// <summary>
    /// Builds the headless Avalonia app; called by <see cref="HeadlessUnitTestSession"/>.
    /// </summary>
    /// <returns>The configured app builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessTestApp>()
            .UseSkia()
            .UseHarfBuzz()
            .WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = Program.DefaultFontFamily })
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .AfterSetup(_ => Logger.Sink = RenderLogSink.Instance);

    /// <inheritdoc/>
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://Baffleword.App.RenderTests/"))
        {
            Source = new Uri("avares://Baffleword/Themes/AppStyles.axaml"),
        });
    }

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        // Every world reached, on the date the captured Dailies show (no season's window), so the shared looks are the
        // same on every run.
        Looks = new LookService(
            new MemorySettings(),
            new LookAssetLoader(NullLogger<LookAssetLoader>.Instance),
            new ApplicationLookResourceTarget(this),
            new Services.AllWorldsReached(),
            new FixedTimeProvider(new DateTimeOffset(Screens.DailyDate, new TimeOnly(12, 0), TimeSpan.Zero)),
            NullLogger<LookService>.Instance);
        Looks.LoadAsync().GetAwaiter().GetResult();
        base.OnFrameworkInitializationCompleted();
    }
}
