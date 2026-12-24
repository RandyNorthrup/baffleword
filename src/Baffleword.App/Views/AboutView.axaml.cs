// <copyright file="AboutView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.ComponentModel;
using Avalonia.Controls;
using Baffleword.App.ViewModels;

/// <summary>
/// About screen: version, legal line, the credits, and the full third-party license notices one button away. Switching
/// between the credits and the notices starts the new page at its top.
/// </summary>
public sealed partial class AboutView : UserControl
{
    private AboutViewModel? _viewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="AboutView"/> class.
    /// </summary>
    public AboutView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _viewModel?.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = DataContext as AboutViewModel;
        _viewModel?.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AboutViewModel.IsShowingLicenses))
        {
            AboutScroller.Offset = default;
            NoticesScroller.Offset = default;
        }
    }
}
