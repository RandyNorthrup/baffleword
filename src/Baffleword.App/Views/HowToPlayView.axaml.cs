// <copyright file="HowToPlayView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.ComponentModel;
using Avalonia.Controls;
using Baffleword.App.ViewModels;

/// <summary>
/// How-to-play view: a section opens at its top when its tab is chosen.
/// </summary>
public sealed partial class HowToPlayView : UserControl
{
    private HowToPlayViewModel? _guide;

    /// <summary>
    /// Initializes a new instance of the <see cref="HowToPlayView"/> class.
    /// </summary>
    public HowToPlayView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _guide?.PropertyChanged -= OnGuideChanged;
        _guide = DataContext as HowToPlayViewModel;
        _guide?.PropertyChanged += OnGuideChanged;
    }

    private void OnGuideChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HowToPlayViewModel.Selected))
        {
            GuideScroller.Offset = default;
        }
    }
}
