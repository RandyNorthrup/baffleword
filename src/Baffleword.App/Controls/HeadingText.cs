// <copyright file="HeadingText.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

/// <summary>
/// A chunky display heading (screen titles and plaques) drawn as live text: the letters filled with a gradient (the
/// look's gold), ringed with a dark outline and lifted by a soft drop shadow. It is a real <see cref="TextBlock"/>, so
/// it lays out, wraps, aligns and reads to a screen reader like any text; only the drawing differs. The letter outlines
/// are built once per layout and reused by every frame, so a heading costs a few path draws.
/// </summary>
/// <remarks>
/// The shadow is the outline blurred by hand: the same shape drawn three times, wider and fainter each time, below
/// and to the right of the letters. That keeps it a vector drawing with no offscreen layer.
/// </remarks>
public sealed class HeadingText : TextBlock
{
    /// <summary>Defines the <see cref="Fill"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<HeadingText, IBrush?>(nameof(Fill));

    /// <summary>Defines the <see cref="Outline"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OutlineProperty =
        AvaloniaProperty.Register<HeadingText, IBrush?>(nameof(Outline));

    /// <summary>Defines the <see cref="OutlineRatio"/> property.</summary>
    public static readonly StyledProperty<double> OutlineRatioProperty =
        AvaloniaProperty.Register<HeadingText, double>(nameof(OutlineRatio), 0.085);

    /// <summary>Defines the <see cref="Shadow"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ShadowProperty =
        AvaloniaProperty.Register<HeadingText, IBrush?>(nameof(Shadow));

    /// <summary>Defines the <see cref="ShadowRatio"/> property.</summary>
    public static readonly StyledProperty<double> ShadowRatioProperty =
        AvaloniaProperty.Register<HeadingText, double>(nameof(ShadowRatio), 0.07);

    // The shadow's three passes: pen width (as multiples of the outline) and opacity.
    private static readonly (double Width, double Opacity)[] _shadowPasses = [(3.2, 0.18), (2.2, 0.3), (1.2, 0.45)];

    private Geometry? _glyphs;
    private object? _glyphsLayout;
    private Point _glyphsOrigin;
    private Pen? _outlinePen;
    private Pen[]? _shadowPens;

    static HeadingText()
    {
        AffectsRender<HeadingText>(FillProperty, OutlineProperty, OutlineRatioProperty, ShadowProperty, ShadowRatioProperty);
    }

    /// <summary>Gets or sets the letter fill, normally a vertical gold gradient.</summary>
    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the outline around every letter.</summary>
    public IBrush? Outline
    {
        get => GetValue(OutlineProperty);
        set => SetValue(OutlineProperty, value);
    }

    /// <summary>Gets or sets the outline width as a share of the font size (outside the letters).</summary>
    public double OutlineRatio
    {
        get => GetValue(OutlineRatioProperty);
        set => SetValue(OutlineRatioProperty, value);
    }

    /// <summary>Gets or sets the drop shadow's color; <see langword="null"/> draws none.</summary>
    public IBrush? Shadow
    {
        get => GetValue(ShadowProperty);
        set => SetValue(ShadowProperty, value);
    }

    /// <summary>Gets or sets how far down the shadow falls, as a share of the font size.</summary>
    public double ShadowRatio
    {
        get => GetValue(ShadowRatioProperty);
        set => SetValue(ShadowRatioProperty, value);
    }

    /// <summary>Gets the outline width in device-independent pixels (outside the letters).</summary>
    public double OutlineWidth => Math.Max(0, OutlineRatio) * FontSize;

    /// <summary>Gets the shadow's downward offset in device-independent pixels.</summary>
    public double ShadowOffset => Math.Max(0, ShadowRatio) * FontSize;

    /// <summary>Gets the number of times the letter outlines were built, for tests of the caching.</summary>
    public int GlyphBuilds { get; private set; }

    /// <inheritdoc/>
    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        ArgumentNullException.ThrowIfNull(context);
        Geometry? glyphs = Glyphs(origin);
        if (glyphs is null)
        {
            base.RenderTextLayout(context, origin);
            return;
        }

        double outline = OutlineWidth;
        if (Shadow is { } shadow && ShadowOffset > 0)
        {
            _shadowPens ??= [.. _shadowPasses.Select(pass => new Pen(shadow, Math.Max(1, outline * pass.Width), lineJoin: PenLineJoin.Round))];
            using (context.PushTransform(Matrix.CreateTranslation(ShadowOffset * 0.35, ShadowOffset)))
            {
                for (int i = 0; i < _shadowPens.Length; i++)
                {
                    using (context.PushOpacity(_shadowPasses[i].Opacity))
                    {
                        context.DrawGeometry(shadow, _shadowPens[i], glyphs);
                    }
                }
            }
        }

        if (Outline is { } stroke && outline > 0)
        {
            // The pen is centered on the outline, so twice the width puts the whole width outside the letters.
            _outlinePen ??= new Pen(stroke, outline * 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            context.DrawGeometry(null, _outlinePen, glyphs);
        }

        context.DrawGeometry(Fill ?? Foreground, null, glyphs);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == OutlineProperty || change.Property == OutlineRatioProperty || change.Property == FontSizeProperty)
        {
            _outlinePen = null;
            _shadowPens = null;
        }
        else if (change.Property == ShadowProperty)
        {
            _shadowPens = null;
        }
    }

    private static void Collect(Drawing drawing, Matrix transform, GeometryCollection into)
    {
        switch (drawing)
        {
            case DrawingGroup group:
                Matrix inner = group.Transform is { } own ? own.Value * transform : transform;
                foreach (Drawing child in group.Children)
                {
                    Collect(child, inner, into);
                }

                break;
            case GlyphRunDrawing { GlyphRun: { } run }:
                if (run.BuildGeometry() is { } outline)
                {
                    outline.Transform = new MatrixTransform(transform);
                    into.Add(outline);
                }

                break;
            default:
                break;
        }
    }

    private Geometry? Glyphs(Point origin)
    {
        // TextBlock rebuilds its layout whenever the text, font, size or available width changes; the outlines follow.
        object layout = TextLayout;
        if (_glyphs is not null && ReferenceEquals(layout, _glyphsLayout) && _glyphsOrigin == origin)
        {
            return _glyphs;
        }

        // Record exactly what TextBlock would draw, then turn its glyph runs into outlines.
        var recording = new DrawingGroup();
        using (DrawingContext recorder = recording.Open())
        {
            TextLayout.Draw(recorder, origin);
        }

        var outlines = new GeometryCollection();
        Collect(recording, Matrix.Identity, outlines);
        _glyphs = outlines.Count == 0 ? null : new GeometryGroup { Children = outlines, FillRule = FillRule.NonZero };
        _glyphsLayout = layout;
        _glyphsOrigin = origin;
        GlyphBuilds++;
        return _glyphs;
    }
}
