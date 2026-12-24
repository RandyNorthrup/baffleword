// <copyright file="CustomSetupView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;

/// <summary>
/// Custom setup view: the board, timer, shortest word and hints of a Custom round, picked with chips.
/// </summary>
public sealed partial class CustomSetupView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomSetupView"/> class.
    /// </summary>
    public CustomSetupView()
    {
        InitializeComponent();
    }
}
