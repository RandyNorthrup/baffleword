// <copyright file="IThemeVariantTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia.Styling;

/// <summary>
/// The object whose requested theme variant drives the app's theme (the Avalonia application in
/// production). Abstracted so the theme service can be unit-tested without an Avalonia platform.
/// </summary>
public interface IThemeVariantTarget
{
    /// <summary>
    /// Gets or sets the requested theme variant; <see cref="ThemeVariant.Default"/> follows the system.
    /// </summary>
    ThemeVariant? RequestedThemeVariant { get; set; }
}
