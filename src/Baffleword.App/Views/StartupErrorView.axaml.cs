// <copyright file="StartupErrorView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;

/// <summary>
/// The screen shown instead of the menu when Baffleword cannot start.
/// </summary>
public sealed partial class StartupErrorView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StartupErrorView"/> class.
    /// </summary>
    public StartupErrorView()
    {
        InitializeComponent();
    }
}
