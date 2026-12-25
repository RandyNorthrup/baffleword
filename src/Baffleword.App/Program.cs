// <copyright file="Program.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App;

using Avalonia;
using Avalonia.Media;

/// <summary>
/// Application bootstrapper.
/// </summary>
public static class Program
{
    /// <summary>
    /// The default font family: the Inter bundled with Avalonia, so text never falls back to a system font and measures
    /// the same on every platform.
    /// </summary>
    public const string DefaultFontFamily = "fonts:Inter#Inter";

    /// <summary>
    /// The name the game holds on Windows while it runs. The installer looks for it, so that nobody replaces or removes a
    /// running game (build/windows/Baffleword.iss).
    /// </summary>
    public const string RunningName = "Baffleword.Running";

    /// <summary>
    /// Starts the desktop application.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    [STAThread]
    public static void Main(string[] args)
    {
        using Mutex? running = MarkAsRunning();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Builds the Avalonia application host.
    /// </summary>
    /// <returns>The configured app builder.</returns>
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = DefaultFontFamily })
            .LogToTrace();
    }

    /// <summary>
    /// Holds <see cref="RunningName"/> on Windows.
    /// </summary>
    /// <returns>The held name, or null where there is nothing to hold.</returns>
    internal static Mutex? MarkAsRunning()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return new Mutex(initiallyOwned: false, RunningName);
        }
        catch (UnauthorizedAccessException)
        {
            // Another game runs as administrator, and holds the name already.
            return null;
        }
    }
}
