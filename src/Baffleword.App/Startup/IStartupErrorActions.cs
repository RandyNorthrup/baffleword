// <copyright file="IStartupErrorActions.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Startup;

/// <summary>
/// What the start-up error screen can do outside itself: open a folder, copy text and quit.
/// </summary>
public interface IStartupErrorActions
{
    /// <summary>
    /// Opens a folder in the system file manager.
    /// </summary>
    /// <param name="path">The folder.</param>
    /// <returns><see langword="true"/> if the file manager opened it.</returns>
    Task<bool> OpenFolderAsync(string path);

    /// <summary>
    /// Puts text on the clipboard.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> if the text was copied.</returns>
    Task<bool> CopyTextAsync(string text);

    /// <summary>
    /// Opens a web page, such as the support page, in the player's browser.
    /// </summary>
    /// <param name="uri">The page.</param>
    /// <returns><see langword="true"/> when the browser was asked to open it.</returns>
    Task<bool> OpenWebPageAsync(Uri uri);

    /// <summary>
    /// Quits Baffleword with a failure exit code.
    /// </summary>
    void Quit();
}
