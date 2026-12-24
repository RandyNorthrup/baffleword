// <copyright file="ArcadeWeatherBanner.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;

/// <summary>
/// The weather's HUD banner on the Arcade game screen (<see cref="ViewModels.ArcadeWeatherViewModel"/>): an event's
/// icon, its name as it is announced and as it starts, and what it does.
/// </summary>
public sealed partial class ArcadeWeatherBanner : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeWeatherBanner"/> class.
    /// </summary>
    public ArcadeWeatherBanner()
    {
        InitializeComponent();
    }
}
