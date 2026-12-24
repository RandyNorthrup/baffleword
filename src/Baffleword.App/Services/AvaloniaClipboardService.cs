// <copyright file="AvaloniaClipboardService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Microsoft.Extensions.Logging;

/// <summary>
/// Copies text through the clipboard of the app's window (<see cref="TopLevel.Clipboard"/>).
/// </summary>
public sealed class AvaloniaClipboardService : IClipboardService
{
    private readonly Func<TopLevel?> _topLevel;
    private readonly ILogger<AvaloniaClipboardService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AvaloniaClipboardService"/> class.
    /// </summary>
    /// <param name="topLevel">Gets the window whose clipboard to use; it may not exist yet.</param>
    /// <param name="logger">The logger instance.</param>
    public AvaloniaClipboardService(Func<TopLevel?> topLevel, ILogger<AvaloniaClipboardService> logger)
    {
        _topLevel = topLevel ?? throw new ArgumentNullException(nameof(topLevel));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_topLevel()?.Clipboard is not { } clipboard)
        {
            _logger.LogWarning("No clipboard is available to copy to");
            return false;
        }

        try
        {
            await clipboard.SetTextAsync(text.ReplaceLineEndings(Environment.NewLine)).ConfigureAwait(true);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not copy to the clipboard");
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<string?> GetTextAsync()
    {
        if (_topLevel()?.Clipboard is not { } clipboard)
        {
            _logger.LogWarning("No clipboard is available to paste from");
            return null;
        }

        try
        {
            return await clipboard.TryGetTextAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not read the clipboard");
            return null;
        }
    }
}
