// <copyright file="RibbonBanner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Baffleword.App.Looks;

/// <summary>
/// The celebration ribbon: a 3-slice banner (its end caps drawn at their own shape, only the middle stretched) at a
/// fixed height, with its child, the heading, on the front band between the caps. Without art it draws nothing and
/// still lays its child out, so the heading shows on its own.
/// </summary>
public sealed class RibbonBanner : Decorator
{
    /// <summary>Defines the <see cref="Art"/> property.</summary>
    public static readonly StyledProperty<RibbonArt?> ArtProperty = AvaloniaProperty.Register<RibbonBanner, RibbonArt?>(nameof(Art));

    /// <summary>Defines the <see cref="RibbonHeight"/> property.</summary>
    public static readonly StyledProperty<double> RibbonHeightProperty = AvaloniaProperty.Register<RibbonBanner, double>(nameof(RibbonHeight), 84);

    // The front band, as shares of the ribbon's height: the tails hang below it.
    private const double BandTop = 0.07;
    private const double BandBottom = 0.70;

    static RibbonBanner()
    {
        AffectsRender<RibbonBanner>(ArtProperty);
        AffectsMeasure<RibbonBanner>(ArtProperty, RibbonHeightProperty);
    }

    /// <summary>Gets or sets the ribbon's art, or <see langword="null"/> for none.</summary>
    public RibbonArt? Art
    {
        get => GetValue(ArtProperty);
        set => SetValue(ArtProperty, value);
    }

    /// <summary>Gets or sets the ribbon's height on screen.</summary>
    public double RibbonHeight
    {
        get => GetValue(RibbonHeightProperty);
        set => SetValue(RibbonHeightProperty, value);
    }

    /// <summary>
    /// Gets the area the heading sits in, inside a ribbon of a size: between the end caps, on the front band.
    /// </summary>
    /// <param name="size">The ribbon's size on screen.</param>
    /// <returns>The heading's area.</returns>
    public Rect BandArea(Size size)
    {
        (double left, double right) = Caps(size.Height);
        double top = size.Height * BandTop;
        return new Rect(left, top, Math.Max(0, size.Width - left - right), Math.Max(0, (size.Height * BandBottom) - top));
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Art is not { } art || art.Image.Size.Width <= 0 || Bounds.Width <= 0)
        {
            return;
        }

        Size source = art.Image.Size;
        Size size = Bounds.Size;
        (double left, double right) = Caps(size.Height);
        double middle = Math.Max(0, size.Width - left - right);
        double sourceMiddle = Math.Max(1, source.Width - art.LeftCap - art.RightCap);

        // Hard edges, as a frame's pieces have: the band and its caps meet between device pixels, and smoothed edges would
        // let what lies behind the ribbon show as a line at each end of the band.
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            context.DrawImage(art.Image, new Rect(0, 0, art.LeftCap, source.Height), new Rect(0, 0, left, size.Height));
            context.DrawImage(art.Image, new Rect(art.LeftCap, 0, sourceMiddle, source.Height), new Rect(left, 0, middle, size.Height));
            context.DrawImage(art.Image, new Rect(source.Width - art.RightCap, 0, art.RightCap, source.Height), new Rect(left + middle, 0, right, size.Height));
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double height = RibbonHeight;
        (double left, double right) = Caps(height);
        Rect band = BandArea(new Size(Math.Max(left + right, double.IsInfinity(availableSize.Width) ? left + right : availableSize.Width), height));
        Child?.Measure(new Size(double.PositiveInfinity, band.Height));
        double childWidth = Child?.DesiredSize.Width ?? 0;
        return new Size(Math.Min(availableSize.Width, left + right + childWidth + (2 * height * BandTop)), height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        Rect band = BandArea(finalSize);
        Child?.Arrange(band);
        return finalSize;
    }

    // The end caps' widths on screen at a height, keeping their shape.
    private (double Left, double Right) Caps(double height)
    {
        if (Art is not { } art || art.Image.Size.Height <= 0)
        {
            return (height * 0.5, height * 0.5);
        }

        double scale = height / art.Image.Size.Height;
        return (art.LeftCap * scale, art.RightCap * scale);
    }
}
