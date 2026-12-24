// <copyright file="CipherGlyph.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Baffleword.Core.Variants;

/// <summary>
/// Draws one cipher symbol (<see cref="CipherGlyphShapes"/>) in a square of <see cref="Size"/>, filled and stroked with
/// <see cref="Foreground"/> over an optional <see cref="Halo"/>, the same rim <see cref="TileGlyph"/> gives a letter so
/// a symbol stays legible over the path trail. Lines never get thinner than <see cref="MinimumStrokePixels"/>, so a
/// small corner mark keeps its shape.
/// </summary>
public sealed class CipherGlyph : Control
{
    /// <summary>The thinnest a stroked line is drawn, in device-independent pixels.</summary>
    public const double MinimumStrokePixels = 1.4;

    /// <summary>Defines the <see cref="Symbol"/> property.</summary>
    public static readonly StyledProperty<int> SymbolProperty =
        AvaloniaProperty.Register<CipherGlyph, int>(nameof(Symbol), -1);

    /// <summary>Defines the <see cref="Size"/> property.</summary>
    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<CipherGlyph, double>(nameof(Size), 24);

    /// <summary>Defines the <see cref="Foreground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<CipherGlyph>();

    /// <summary>Defines the <see cref="Halo"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HaloProperty =
        AvaloniaProperty.Register<CipherGlyph, IBrush?>(nameof(Halo));

    /// <summary>Defines the <see cref="HaloRatio"/> property.</summary>
    public static readonly StyledProperty<double> HaloRatioProperty =
        AvaloniaProperty.Register<CipherGlyph, double>(nameof(HaloRatio), 0.08);

    private static readonly Geometry?[] _fills = new Geometry?[CipherSymbols.Count];
    private static readonly Geometry?[] _strokes = new Geometry?[CipherSymbols.Count];
    private static readonly bool[] _parsed = new bool[CipherSymbols.Count];

    private Pen? _pen;
    private Pen? _haloStrokePen;
    private Pen? _haloFillPen;

    static CipherGlyph()
    {
        AffectsMeasure<CipherGlyph>(SizeProperty, HaloRatioProperty);
        AffectsRender<CipherGlyph>(SymbolProperty, ForegroundProperty, HaloProperty);
    }

    /// <summary>Gets or sets the symbol number, 0 to 25; anything else draws nothing.</summary>
    public int Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    /// <summary>Gets or sets the edge of the square the symbol is drawn in.</summary>
    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>Gets or sets the symbol's fill and line color.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Gets or sets the rim drawn around the symbol beneath it.</summary>
    public IBrush? Halo
    {
        get => GetValue(HaloProperty);
        set => SetValue(HaloProperty, value);
    }

    /// <summary>Gets or sets how far the halo reaches outside the symbol, as a fraction of <see cref="Size"/>.</summary>
    public double HaloRatio
    {
        get => GetValue(HaloRatioProperty);
        set => SetValue(HaloRatioProperty, value);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int symbol = Symbol;
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (symbol < 0 || symbol >= CipherSymbols.Count || size <= 0)
        {
            return;
        }

        (Geometry? fill, Geometry? stroke) = Shape(symbol);
        double scale = size / CipherGlyphShapes.DesignSize;
        double left = (Bounds.Width - size) / 2;
        double top = (Bounds.Height - size) / 2;
        double lineWidth = Math.Max(CipherGlyphShapes.StrokeWidth, MinimumStrokePixels / scale);
        double halo = Math.Max(0, HaloRatio) * CipherGlyphShapes.DesignSize;

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(left, top)))
        {
            if (Halo is { } haloBrush && halo > 0)
            {
                if (stroke is not null)
                {
                    _haloStrokePen = PenFor(_haloStrokePen, haloBrush, lineWidth + (2 * halo));
                    context.DrawGeometry(null, _haloStrokePen, stroke);
                }

                if (fill is not null)
                {
                    _haloFillPen = PenFor(_haloFillPen, haloBrush, 2 * halo);
                    context.DrawGeometry(null, _haloFillPen, fill);
                }
            }

            if (Foreground is not { } foreground)
            {
                return;
            }

            if (fill is not null)
            {
                context.DrawGeometry(foreground, null, fill);
            }

            if (stroke is not null)
            {
                _pen = PenFor(_pen, foreground, lineWidth);
                context.DrawGeometry(null, _pen, stroke);
            }
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double size = Math.Max(0, Size);
        return new Size(size, size);
    }

    private static (Geometry? Fill, Geometry? Stroke) Shape(int symbol)
    {
        // Parsed once, on first use (always on the UI thread, which owns rendering state), and shared by every glyph.
        if (!_parsed[symbol])
        {
            CipherGlyphShape shape = CipherGlyphShapes.All[symbol];
            _fills[symbol] = shape.Fill is { } fill ? StreamGeometry.Parse(fill) : null;
            _strokes[symbol] = shape.Stroke is { } stroke ? StreamGeometry.Parse(stroke) : null;
            _parsed[symbol] = true;
        }

        return (_fills[symbol], _strokes[symbol]);
    }

    private static Pen PenFor(Pen? current, IBrush brush, double thickness)
    {
        return current is not null && ReferenceEquals(current.Brush, brush) && Math.Abs(current.Thickness - thickness) < 0.001
            ? current
            : new Pen(brush, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    }
}
