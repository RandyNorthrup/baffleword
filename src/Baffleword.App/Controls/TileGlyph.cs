// <copyright file="TileGlyph.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

/// <summary>
/// A board tile's letter, drawn in its own layer above the path trail so the trail never covers it. The letter is
/// filled with <see cref="Foreground"/> over a rounded <see cref="Halo"/> stroke around its outline, which keeps it
/// legible against the bright trail running beneath it (and is invisible against the tile when the halo matches it).
/// </summary>
/// <remarks>
/// With <see cref="FitRatio"/> set, text wider than that share of the room it is given is drawn smaller until it fits,
/// so a Numbers tile such as <c>17·21</c> stays on its tile on every board. Short text keeps <see cref="FontSize"/>.
/// </remarks>
public sealed class TileGlyph : Control
{
    /// <summary>Defines the <see cref="Text"/> property.</summary>
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<TileGlyph, string?>(nameof(Text));

    /// <summary>Defines the <see cref="FontFamily"/> property.</summary>
    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextElement.FontFamilyProperty.AddOwner<TileGlyph>();

    /// <summary>Defines the <see cref="FontSize"/> property.</summary>
    public static readonly StyledProperty<double> FontSizeProperty =
        TextElement.FontSizeProperty.AddOwner<TileGlyph>();

    /// <summary>Defines the <see cref="FontWeight"/> property.</summary>
    public static readonly StyledProperty<FontWeight> FontWeightProperty =
        TextElement.FontWeightProperty.AddOwner<TileGlyph>();

    /// <summary>Defines the <see cref="Foreground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<TileGlyph>();

    /// <summary>Defines the <see cref="Halo"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HaloProperty =
        AvaloniaProperty.Register<TileGlyph, IBrush?>(nameof(Halo));

    /// <summary>Defines the <see cref="HaloRatio"/> property.</summary>
    public static readonly StyledProperty<double> HaloRatioProperty =
        AvaloniaProperty.Register<TileGlyph, double>(nameof(HaloRatio), 0.1);

    /// <summary>Defines the <see cref="FitRatio"/> property.</summary>
    public static readonly StyledProperty<double> FitRatioProperty =
        AvaloniaProperty.Register<TileGlyph, double>(nameof(FitRatio));

    // The smallest share of the font size that fitting may shrink text to.
    private const double SmallestFitScale = 0.5;

    private FormattedText? _text;
    private Geometry? _outline;
    private Pen? _haloPen;
    private double _drawnFontSize = double.NaN;

    static TileGlyph()
    {
        AffectsMeasure<TileGlyph>(TextProperty, FontFamilyProperty, FontSizeProperty, FontWeightProperty, HaloRatioProperty, FitRatioProperty);
        AffectsRender<TileGlyph>(ForegroundProperty, HaloProperty);
    }

    /// <summary>Gets or sets the letter (or letters, for example "Qu").</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the font family.</summary>
    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    /// <summary>Gets or sets the font size.</summary>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>Gets or sets the font weight.</summary>
    public FontWeight FontWeight
    {
        get => GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    /// <summary>Gets or sets the letter fill.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Gets or sets the stroke drawn around the letter's outline, beneath the fill.</summary>
    public IBrush? Halo
    {
        get => GetValue(HaloProperty);
        set => SetValue(HaloProperty, value);
    }

    /// <summary>Gets or sets how far the halo reaches outside the letter, as a fraction of the font size.</summary>
    public double HaloRatio
    {
        get => GetValue(HaloRatioProperty);
        set => SetValue(HaloRatioProperty, value);
    }

    /// <summary>
    /// Gets or sets the share of the available width the text may take, halo included, before it is drawn smaller to
    /// fit; 0 (the default) never shrinks it.
    /// </summary>
    public double FitRatio
    {
        get => GetValue(FitRatioProperty);
        set => SetValue(FitRatioProperty, value);
    }

    /// <summary>Gets the font size the text is drawn at: <see cref="FontSize"/>, or less when it had to fit.</summary>
    public double DrawnFontSize => double.IsNaN(_drawnFontSize) ? FontSize : _drawnFontSize;

    /// <summary>Gets how far the halo reaches outside the letter, in device-independent pixels.</summary>
    public double HaloWidth => Math.Max(0, HaloRatio) * DrawnFontSize;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        FormattedText? text = EnsureText();
        if (text is null)
        {
            return;
        }

        Point origin = Origin(text);
        IBrush? halo = Halo;
        if (halo is not null && HaloWidth > 0)
        {
            _outline ??= text.BuildGeometry(origin);
            if (_outline is not null)
            {
                // The pen is centered on the outline, so twice the halo width puts HaloWidth outside the letter.
                if (_haloPen is null || !ReferenceEquals(_haloPen.Brush, halo) || Math.Abs(_haloPen.Thickness - (HaloWidth * 2)) > 0.001)
                {
                    _haloPen = new Pen(halo, HaloWidth * 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                }

                context.DrawGeometry(null, _haloPen, _outline);
            }
        }

        if (Foreground is { } foreground)
        {
            text.SetForegroundBrush(foreground);
            context.DrawText(text, origin);
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        SetDrawnFontSize(FontSize);
        FormattedText? text = EnsureText();
        if (text is null)
        {
            return default;
        }

        if (FitRatio > 0 && double.IsFinite(availableSize.Width))
        {
            double room = availableSize.Width * FitRatio;
            double width = text.WidthIncludingTrailingWhitespace + (HaloWidth * 2);
            if (width > room && width > 0)
            {
                SetDrawnFontSize(FontSize * Math.Max(SmallestFitScale, room / width));
                text = EnsureText()!;
            }
        }

        double halo = HaloWidth;
        return new Size(text.WidthIncludingTrailingWhitespace + (halo * 2), text.Height + (halo * 2));
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty || change.Property == FontFamilyProperty || change.Property == FontSizeProperty
            || change.Property == FontWeightProperty)
        {
            _text = null;
            _outline = null;
        }
        else if (change.Property == HaloRatioProperty)
        {
            _outline = null;
            _haloPen = null;
        }
        else if (change.Property == HaloProperty)
        {
            _haloPen = null;
        }
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        // The letter is centered in the arranged box, so a new size moves its outline.
        _outline = null;
        return base.ArrangeOverride(finalSize);
    }

    private Point Origin(FormattedText text) => new(
        (Bounds.Width - text.WidthIncludingTrailingWhitespace) / 2,
        (Bounds.Height - text.Height) / 2);

    private void SetDrawnFontSize(double size)
    {
        if (Math.Abs(DrawnFontSize - size) > 0.001 || double.IsNaN(_drawnFontSize))
        {
            _drawnFontSize = size;
            _text = null;
            _outline = null;
        }
    }

    private FormattedText? EnsureText()
    {
        string? letters = Text;
        if (string.IsNullOrEmpty(letters))
        {
            return null;
        }

        return _text ??= new FormattedText(
            letters,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyle.Normal, FontWeight),
            DrawnFontSize,
            Foreground);
    }
}
