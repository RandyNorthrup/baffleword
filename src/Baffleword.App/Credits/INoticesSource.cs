// <copyright file="INoticesSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// Where the About screen reads the full third-party license notices from.
/// </summary>
public interface INoticesSource
{
    /// <summary>
    /// Reads the notices.
    /// </summary>
    /// <returns>The notices' text (Markdown), or <see langword="null"/> when the file is missing or can't be read.</returns>
    string? Read();
}
