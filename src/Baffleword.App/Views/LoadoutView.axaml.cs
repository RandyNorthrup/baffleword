// <copyright file="LoadoutView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

/// <summary>The between-stage consumable selection.</summary>
public sealed partial class LoadoutView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="LoadoutView"/> class.</summary>
    public LoadoutView()
    {
        InitializeComponent();
    }

    private void OnSlotChosen(object? sender, RoutedEventArgs args)
    {
        if (sender is Button button && button.Classes.Contains(":focus-visible"))
        {
            Dispatcher.UIThread.Post(() => BankItems.GetVisualDescendants().OfType<Button>().FirstOrDefault()?.Focus(NavigationMethod.Tab), DispatcherPriority.Loaded);
        }
    }
}
