// <copyright file="ApplicationThemeVariantTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia;
using Avalonia.Styling;

/// <summary>
/// Applies theme variants to an Avalonia <see cref="Application"/>.
/// </summary>
public sealed class ApplicationThemeVariantTarget : IThemeVariantTarget
{
    private readonly Application _application;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationThemeVariantTarget"/> class.
    /// </summary>
    /// <param name="application">The application whose theme variant is controlled.</param>
    public ApplicationThemeVariantTarget(Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    /// <inheritdoc/>
    public ThemeVariant? RequestedThemeVariant
    {
        get => _application.RequestedThemeVariant;
        set => _application.RequestedThemeVariant = value;
    }
}
