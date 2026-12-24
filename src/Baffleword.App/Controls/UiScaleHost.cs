// <copyright file="UiScaleHost.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Baffleword.App.Services;

/// <summary>
/// Lays its content out at <c>1 / scale</c> of its own size and draws it scaled, so every screen, its frames, text and
/// effects grow together with the window: the one UI scale of the game. The scale is published as the inherited
/// <see cref="ScaleProperty"/>, which the controls that compose pictures at device pixels (nine-slice frames, the title's
/// sprites) multiply into the window's render scaling, so they stay crisp.
/// </summary>
public sealed class UiScaleHost : Decorator
{
    /// <summary>
    /// The window height every screen was designed at (the Steam Deck's): Auto scales by the height over this.
    /// </summary>
    public const double DesignHeight = 800;

    /// <summary>
    /// The smallest UI scale: screens never shrink below their designed size.
    /// </summary>
    public const double MinimumScale = 1.0;

    /// <summary>
    /// The largest UI scale: enough for a 5K window (3.6) to keep the composition of a full HD one.
    /// </summary>
    public const double MaximumScale = 4.0;

    /// <summary>
    /// Defines the <see cref="UiSize"/> property.
    /// </summary>
    public static readonly StyledProperty<UiSize> UiSizeProperty =
        AvaloniaProperty.Register<UiScaleHost, UiSize>(nameof(UiSize), UiSize.Auto);

    /// <summary>
    /// Identifies the Scale attached property, inherited by everything in the host: the UI scale it is drawn at.
    /// </summary>
    public static readonly AttachedProperty<double> ScaleProperty =
        AvaloniaProperty.RegisterAttached<UiScaleHost, Visual, double>("Scale", 1.0, inherits: true);

    /// <summary>
    /// Turns the inherited <see cref="ScaleProperty"/> into a transform, for a popup (a tooltip) that draws outside the
    /// host's own and would otherwise stay at its designed size on a large screen.
    /// </summary>
    public static readonly IValueConverter ToTransform =
        new FuncValueConverter<double, ITransform>(scale => new ScaleTransform(scale, scale));

    // The smallest layout any scale may leave a screen: the minimum window's.
    private static readonly Size _minimumLayout = new(800, 600);

    static UiScaleHost()
    {
        AffectsMeasure<UiScaleHost>(UiSizeProperty);
        ClipToBoundsProperty.OverrideDefaultValue<UiScaleHost>(true);
    }

    /// <summary>
    /// Gets or sets the player's UI size.
    /// </summary>
    public UiSize UiSize
    {
        get => GetValue(UiSizeProperty);
        set => SetValue(UiSizeProperty, value);
    }

    /// <summary>
    /// Gets the UI scale <paramref name="visual"/> is drawn at (1 outside a host).
    /// </summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The scale.</returns>
    public static double GetScale(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return visual.GetValue(ScaleProperty);
    }

    /// <summary>
    /// Gets the device pixels per layout unit <paramref name="visual"/> is drawn at: the window's render scaling times
    /// the UI scale.
    /// </summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The device pixels per layout unit.</returns>
    public static double DevicePixelsPerUnit(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return (TopLevel.GetTopLevel(visual)?.RenderScaling ?? 1) * GetScale(visual);
    }

    /// <summary>
    /// Works out the UI scale for a window: for Auto the window's height over <see cref="DesignHeight"/>, otherwise the
    /// chosen size; never so large that a screen would be laid out smaller than 800 x 600, and between
    /// <see cref="MinimumScale"/> and <see cref="MaximumScale"/>.
    /// </summary>
    /// <param name="window">The window's size in device-independent pixels.</param>
    /// <param name="size">The player's UI size.</param>
    /// <returns>The scale.</returns>
    public static double ScaleFor(Size window, UiSize size)
    {
        if (!double.IsFinite(window.Width) || !double.IsFinite(window.Height) || window.Width <= 0 || window.Height <= 0)
        {
            return MinimumScale;
        }

        double wanted = size switch
        {
            UiSize.Percent100 => 1.0,
            UiSize.Percent125 => 1.25,
            UiSize.Percent150 => 1.5,
            _ => window.Height / DesignHeight,
        };
        double fit = Math.Min(window.Width / _minimumLayout.Width, window.Height / _minimumLayout.Height);
        return Math.Clamp(Math.Min(wanted, fit), MinimumScale, MaximumScale);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double scale = ScaleFor(availableSize, UiSize);
        Apply(scale);
        if (Child is not { } child)
        {
            return default;
        }

        child.Measure(new Size(availableSize.Width / scale, availableSize.Height / scale));
        return new Size(
            double.IsFinite(availableSize.Width) ? availableSize.Width : child.DesiredSize.Width * scale,
            double.IsFinite(availableSize.Height) ? availableSize.Height : child.DesiredSize.Height * scale);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        double scale = ScaleFor(finalSize, UiSize);
        Apply(scale);
        Child?.Arrange(new Rect(0, 0, finalSize.Width / scale, finalSize.Height / scale));
        return finalSize;
    }

    private void Apply(double scale)
    {
        if (Math.Abs(GetValue(ScaleProperty) - scale) > 1e-9)
        {
            SetValue(ScaleProperty, scale);
        }

        if (Child is not { } child)
        {
            return;
        }

        // The host clips for its child. Avalonia works out which part of a scaled control shows by its unscaled bounds
        // when the control clips itself, and a virtualized list inside would then stop short of its foot.
        child.ClipToBounds = false;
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
