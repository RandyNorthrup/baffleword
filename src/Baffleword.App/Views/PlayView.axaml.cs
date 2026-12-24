// <copyright file="PlayView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Baffleword.App.Controls;
using Baffleword.App.ViewModels;

/// <summary>
/// Play hub view: the ways to start a round, grouped by play style, each with its Scape button. Opening a scape picker
/// moves the focus to its chosen card; closing it gives the focus back to the button that opened it.
/// </summary>
public sealed partial class PlayView : UserControl
{
    // A jump lands a section this far under the hub's top edge, so its frame shows.
    private const double JumpMargin = 4;

    private PlayViewModel? _watched;
    private IInputElement? _opener;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayView"/> class.
    /// </summary>
    public PlayView()
    {
        InitializeComponent();
        HubScroller.ScrollChanged += (_, _) => UpdateScrollCue();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _watched?.PropertyChanged -= OnViewModelPropertyChanged;
        _watched = DataContext as PlayViewModel;
        _watched?.PropertyChanged += OnViewModelPropertyChanged;
    }

    // m10: a jump strip button scrolls the hub to its section, named or (a play style) by its title.
    private void OnJump(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target } || HubScroller.Content is not Visual content)
        {
            return;
        }

        List<Control> controls = [.. content.GetVisualDescendants().OfType<Control>()];
        Control? section = controls.Find(c => c.Name == target)
            ?? controls.Find(c => c is NineSliceFrame && c.DataContext is PlaySectionViewModel style && style.Title == target);
        if (section?.TransformToVisual(content) is not { } placed)
        {
            return;
        }

        double end = Math.Max(0, HubScroller.Extent.Height - HubScroller.Viewport.Height);
        HubScroller.Offset = new Vector(HubScroller.Offset.X, Math.Clamp(placed.M32 - JumpMargin, 0, end));
    }

    // m10: the cue shows while more of the hub lies below its bottom edge.
    private void UpdateScrollCue() =>
        ScrollCue.IsVisible = HubScroller.Offset.Y + HubScroller.Viewport.Height < HubScroller.Extent.Height - 2;

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlayViewModel.IsPickerOpen) || sender is not PlayViewModel viewModel)
        {
            return;
        }

        if (viewModel.IsPickerOpen)
        {
            _opener ??= TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

            // The cards are laid out on the next pass; the focus goes to the chosen one once they are.
            Dispatcher.UIThread.Post(() => Picker.FocusChosenCard(), DispatcherPriority.Loaded);
            return;
        }

        IInputElement? opener = _opener;
        _opener = null;
        if (opener is Visual visual && visual.IsAttachedToVisualTree())
        {
            Dispatcher.UIThread.Post(() => opener.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
        }
    }
}
