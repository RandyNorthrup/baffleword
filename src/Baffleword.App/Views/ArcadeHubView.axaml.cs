// <copyright file="ArcadeHubView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

/// <summary>
/// The Arcade hub: the coins, the stars and the bank, Endless with its bests, and the worlds of the Level Run.
/// </summary>
public sealed partial class ArcadeHubView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeHubView"/> class.
    /// </summary>
    public ArcadeHubView()
    {
        InitializeComponent();
    }

    private void OnOtherModes(object? sender, RoutedEventArgs e)
    {
        if (HubScroller.Content is Visual content && EndlessSection.TranslatePoint(default, content) is { } start)
        {
            double end = Math.Max(0, HubScroller.Extent.Height - HubScroller.Viewport.Height);
            HubScroller.Offset = new Vector(0, Math.Clamp(start.Y - 6, 0, end));
            PlayEndlessButton.Focus(sender is Button button && button.Classes.Contains(":focus-visible") ? NavigationMethod.Tab : NavigationMethod.Pointer);
        }
    }
}
