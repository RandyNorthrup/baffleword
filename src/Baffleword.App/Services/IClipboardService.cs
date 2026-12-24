// <copyright file="IClipboardService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Puts text on the system clipboard (a board code to share, or a Daily result) and reads it back (a board code to paste).
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Copies text to the clipboard. Line breaks become the platform's own.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> if the text is on the clipboard; <see langword="false"/> if it could not be copied.</returns>
    Task<bool> SetTextAsync(string text);

    /// <summary>
    /// Reads the clipboard's text.
    /// </summary>
    /// <returns>The text; <see langword="null"/> when the clipboard holds none or could not be read.</returns>
    Task<string?> GetTextAsync();
}
