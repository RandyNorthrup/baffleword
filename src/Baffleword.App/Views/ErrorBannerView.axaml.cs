// <copyright file="ErrorBannerView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Baffleword.App.ViewModels;

/// <summary>
/// The error banner. Each message it shows hides by itself after <see cref="ErrorBannerViewModel.Lifetime"/> unless a
/// newer one replaced it or the player dismissed it.
/// </summary>
public sealed partial class ErrorBannerView : UserControl
{
    private ErrorBannerViewModel? _banner;

    /// <summary>
    /// Initializes a new instance of the <see cref="ErrorBannerView"/> class.
    /// </summary>
    public ErrorBannerView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _banner?.PropertyChanged -= OnBannerChanged;
        _banner = DataContext as ErrorBannerViewModel;
        _banner?.PropertyChanged += OnBannerChanged;
    }

    private void OnBannerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ErrorBannerViewModel.Shown) && _banner is { } banner)
        {
            int shown = banner.Shown;
            DispatcherTimer.RunOnce(() => banner.Expire(shown), ErrorBannerViewModel.Lifetime);
        }
    }
}
