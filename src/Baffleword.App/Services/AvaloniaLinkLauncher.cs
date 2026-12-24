// <copyright file="AvaloniaLinkLauncher.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia.Controls;
using Microsoft.Extensions.Logging;

/// <summary>
/// Opens web pages through the window's platform launcher. Only absolute http and https addresses are opened.
/// </summary>
/// <param name="topLevel">Gets the window whose launcher opens the page.</param>
/// <param name="logger">The logger.</param>
public sealed class AvaloniaLinkLauncher(Func<TopLevel?> topLevel, ILogger<AvaloniaLinkLauncher> logger) : ILinkLauncher
{
    private readonly Func<TopLevel?> _topLevel = topLevel ?? throw new ArgumentNullException(nameof(topLevel));
    private readonly ILogger<AvaloniaLinkLauncher> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Tells whether an address is one the game opens: an absolute http or https address.
    /// </summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for a web page.</returns>
    public static bool IsWebPage(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <inheritdoc/>
    public async Task<bool> OpenAsync(Uri uri)
    {
        if (!IsWebPage(uri) || _topLevel() is not { } window)
        {
            return false;
        }

        try
        {
            return await window.Launcher.LaunchUriAsync(uri).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _logger.LogWarning(ex, "Couldn't open {Uri}", uri);
            return false;
        }
    }
}
