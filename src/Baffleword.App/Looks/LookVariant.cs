// <copyright file="LookVariant.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// A theme variant a look provides art and colors for. A look with both follows the player's light or dark theme;
/// a look with one variant shows it in both themes.
/// </summary>
public enum LookVariant
{
    /// <summary>The daylight version.</summary>
    Light,

    /// <summary>The evening version.</summary>
    Dark,
}
