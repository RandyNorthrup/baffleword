// <copyright file="TileopediaView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Baffleword.App.ViewModels;

/// <summary>The campaign field guide.</summary>
public sealed partial class TileopediaView : UserControl
{
    private TileopediaViewModel? _journal;

    /// <summary>Initializes a new instance of the <see cref="TileopediaView"/> class.</summary>
    public TileopediaView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Show(DataContext as TileopediaViewModel);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Show(null);
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (VisualRoot is not null)
        {
            Show(DataContext as TileopediaViewModel);
        }
    }

    private void Show(TileopediaViewModel? journal)
    {
        if (!ReferenceEquals(_journal, journal))
        {
            _journal?.SetPreviewVisible(false);
            _journal = journal;
            journal?.SetPreviewVisible(true);
        }
    }
}
