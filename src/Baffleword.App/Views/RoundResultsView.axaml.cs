// <copyright file="RoundResultsView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Baffleword.App.Effects;

/// <summary>
/// The round results screen.
/// </summary>
public sealed partial class RoundResultsView : UserControl
{
    /// <summary>
    /// The class the root takes when reduced motion is on: the Daily streak shows without popping in.
    /// </summary>
    public const string StillClass = "still";

    /// <summary>
    /// The class the root takes from <see cref="WideWidth"/> up: the column widens and the award card's words run in two
    /// columns.
    /// </summary>
    public const string WideClass = "wide";

    /// <summary>The window width from which the award card's words run in two columns.</summary>
    public const double WideWidth = 1280;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoundResultsView"/> class.
    /// </summary>
    public RoundResultsView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Root.Classes.Set(StillClass, FxScope.GetBroadcaster(this)?.ReducedMotion ?? false);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnSizeChanged(e);
        Root.Classes.Set(WideClass, e.NewSize.Width >= WideWidth);
    }
}
