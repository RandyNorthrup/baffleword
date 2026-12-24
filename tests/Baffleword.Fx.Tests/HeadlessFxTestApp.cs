// <copyright file="HeadlessFxTestApp.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using global::Avalonia;
using global::Avalonia.Headless;
using global::Avalonia.Themes.Fluent;

/// <summary>
/// Minimal headless application with real Skia drawing, so the effects layer's composition visual renders through
/// the same lease API as on desktop (raster, no GPU context).
/// </summary>
public sealed class HeadlessFxTestApp : Application
{
    /// <summary>
    /// Builds the headless Avalonia app; called by <see cref="HeadlessUnitTestSession"/>.
    /// </summary>
    /// <returns>The configured app builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessFxTestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    /// <inheritdoc/>
    public override void Initialize() => Styles.Add(new FluentTheme());
}
