// <copyright file="WindowStartupErrorActions.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Startup;

using System.IO;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

/// <summary>
/// The start-up error screen's actions on the desktop: the window's launcher and clipboard, and the application
/// lifetime.
/// </summary>
public sealed class WindowStartupErrorActions : IStartupErrorActions
{
    private const int FailureExitCode = 1;

    private readonly TopLevel _window;
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowStartupErrorActions"/> class.
    /// </summary>
    /// <param name="window">The window that shows the error screen.</param>
    /// <param name="desktop">The desktop application lifetime.</param>
    public WindowStartupErrorActions(TopLevel window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _desktop = desktop ?? throw new ArgumentNullException(nameof(desktop));
    }

    /// <inheritdoc/>
    public Task<bool> OpenFolderAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return _window.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }

    /// <inheritdoc/>
    public Task<bool> OpenWebPageAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return Services.AvaloniaLinkLauncher.IsWebPage(uri) ? _window.Launcher.LaunchUriAsync(uri) : Task.FromResult(false);
    }

    /// <inheritdoc/>
    public async Task<bool> CopyTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_window.Clipboard is not { } clipboard)
        {
            return false;
        }

        await clipboard.SetTextAsync(text).ConfigureAwait(true);
        return true;
    }

    /// <inheritdoc/>
    public void Quit() => _desktop.Shutdown(FailureExitCode);
}
