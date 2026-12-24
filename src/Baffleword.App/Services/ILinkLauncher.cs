// <copyright file="ILinkLauncher.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Opens a web page in the player's browser: a credit's license or source, or the support page.
/// </summary>
public interface ILinkLauncher
{
    /// <summary>
    /// Opens a web page.
    /// </summary>
    /// <param name="uri">The page: an absolute http or https address; anything else is refused.</param>
    /// <returns><see langword="true"/> when the browser was asked to open it.</returns>
    Task<bool> OpenAsync(Uri uri);
}
