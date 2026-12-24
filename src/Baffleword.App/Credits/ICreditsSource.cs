// <copyright file="ICreditsSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// Supplies the credits data files shown on the About screen.
/// </summary>
public interface ICreditsSource
{
    /// <summary>
    /// Lists every credits file, in a stable order.
    /// </summary>
    /// <returns>The credits files.</returns>
    IReadOnlyList<CreditsFile> GetFiles();
}
