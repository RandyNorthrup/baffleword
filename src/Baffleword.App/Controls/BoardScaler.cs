// <copyright file="BoardScaler.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

/// <summary>
/// Draws a round's board stage at the board scale its layout chose (<see cref="BoardSizing"/>): the stage is laid out at
/// its designed size, in its own coordinates, and drawn scaled, so its tiles, letters, effect layers, motion and hit
/// testing keep working unchanged. The stage's frames and sprites see the combined scale (<see cref="UiScaleHost.ScaleProperty"/>),
/// so they compose at the device pixels it gives.
/// </summary>
public sealed class BoardScaler : Decorator
{
    /// <summary>
    /// Identifies the <see cref="Scale"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ScaleProperty =
        AvaloniaProperty.Register<BoardScaler, double>(nameof(Scale), 1.0, validate: value => double.IsFinite(value) && value > 0);

    static BoardScaler()
    {
        AffectsMeasure<BoardScaler>(ScaleProperty);
    }

    /// <summary>
    /// Gets or sets the board scale the stage is drawn at.
    /// </summary>
    public double Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not { } child)
        {
            return default;
        }

        child.Measure(Size.Infinity);
        return child.DesiredSize * Scale;
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            Apply(child);
            child.Arrange(new Rect(child.DesiredSize));
        }

        return finalSize;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UiScaleHost.ScaleProperty && Child is { } child)
        {
            Apply(child);
        }
    }

    private void Apply(Control child)
    {
        double scale = Scale;
        double combined = UiScaleHost.GetScale(this) * scale;
        if (Math.Abs(UiScaleHost.GetScale(child) - combined) > 1e-9)
        {
            child.SetValue(UiScaleHost.ScaleProperty, combined);
        }

        if (Math.Abs(scale - 1) < 1e-9)
        {
            child.RenderTransform = null;
            return;
        }

        if (child.RenderTransform is not ScaleTransform current || Math.Abs(current.ScaleX - scale) > 1e-9)
        {
            child.RenderTransformOrigin = RelativePoint.TopLeft;
            child.RenderTransform = new ScaleTransform(scale, scale);
        }
    }
}
