// <copyright file="NineSliceFrame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering;
using Baffleword.App.Looks;

/// <summary>
/// A decorator that draws a look's 9-slice frame behind its child: the art cut into corners, edges and center (see
/// <see cref="NineSlice"/>), snapped to device pixels so it stays crisp at any display scale, from art shared by every
/// frame of the same slot. Interaction states draw their own art or a tint of the normal art (<see cref="State"/>), and
/// keyboard focus draws a two-tone ring that shows on light and dark surroundings alike (<see cref="ShowsFocus"/>).
/// The content keeps clear of the skin's rim (<see cref="ContentPadding"/>). Without a skin it draws a plain rounded
/// rectangle from <see cref="Background"/> and <see cref="BorderBrush"/>.
/// </summary>
public sealed class NineSliceFrame : Decorator, ICustomHitTest
{
    /// <summary>The width of the focus ring's outer (light) band.</summary>
    public const double FocusRingWidth = 3;

    /// <summary>The width of the focus ring's inner (dark) band.</summary>
    public const double FocusRingInnerWidth = 1.5;

    /// <summary>How far outside the frame the focus ring's outer band is centered.</summary>
    public const double FocusRingOffset = 2.5;

    /// <summary>Defines the <see cref="Skin"/> property.</summary>
    public static readonly StyledProperty<FrameSkin?> SkinProperty =
        AvaloniaProperty.Register<NineSliceFrame, FrameSkin?>(nameof(Skin));

    /// <summary>Defines the <see cref="State"/> property.</summary>
    public static readonly StyledProperty<FrameVisualState> StateProperty =
        AvaloniaProperty.Register<NineSliceFrame, FrameVisualState>(nameof(State));

    /// <summary>Defines the <see cref="ShowsFocus"/> property.</summary>
    public static readonly StyledProperty<bool> ShowsFocusProperty =
        AvaloniaProperty.Register<NineSliceFrame, bool>(nameof(ShowsFocus));

    /// <summary>Defines the <see cref="IsNarrow"/> property.</summary>
    public static readonly StyledProperty<bool> IsNarrowProperty =
        AvaloniaProperty.Register<NineSliceFrame, bool>(nameof(IsNarrow));

    /// <summary>Defines the <see cref="Background"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        Border.BackgroundProperty.AddOwner<NineSliceFrame>();

    /// <summary>Defines the <see cref="BorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        Border.BorderBrushProperty.AddOwner<NineSliceFrame>();

    /// <summary>Defines the <see cref="BorderThickness"/> property.</summary>
    public static readonly StyledProperty<Thickness> BorderThicknessProperty =
        Border.BorderThicknessProperty.AddOwner<NineSliceFrame>();

    /// <summary>Defines the <see cref="CornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
        Border.CornerRadiusProperty.AddOwner<NineSliceFrame>();

    /// <summary>Defines the <see cref="FocusRingBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FocusRingBrushProperty =
        AvaloniaProperty.Register<NineSliceFrame, IBrush?>(nameof(FocusRingBrush));

    /// <summary>Defines the <see cref="FocusRingInnerBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FocusRingInnerBrushProperty =
        AvaloniaProperty.Register<NineSliceFrame, IBrush?>(nameof(FocusRingInnerBrush));

    private const double FocusGlowWidth = 7;
    private const double FocusGlowOpacity = 0.35;

    private IReadOnlyList<NineSlicePiece> _pieces = [];
    private (Size Size, FrameSkin? Skin, double PixelScale) _piecesKey;
    private Pen? _ringPen;
    private Pen? _innerPen;
    private Pen? _glowPen;

    static NineSliceFrame()
    {
        AffectsRender<NineSliceFrame>(
            SkinProperty,
            StateProperty,
            ShowsFocusProperty,
            BackgroundProperty,
            BorderBrushProperty,
            BorderThicknessProperty,
            CornerRadiusProperty,
            FocusRingBrushProperty,
            FocusRingInnerBrushProperty);

        // A skin's rim can need more room than the frame's own padding gives its content.
        AffectsMeasure<NineSliceFrame>(SkinProperty, IsNarrowProperty);
    }

    /// <summary>Gets or sets the look's frame to draw; <see langword="null"/> draws the plain fallback.</summary>
    public FrameSkin? Skin
    {
        get => GetValue(SkinProperty);
        set => SetValue(SkinProperty, value);
    }

    /// <summary>Gets or sets the interaction state the frame shows.</summary>
    public FrameVisualState State
    {
        get => GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the frame shows the keyboard focus ring.</summary>
    public bool ShowsFocus
    {
        get => GetValue(ShowsFocusProperty);
        set => SetValue(ShowsFocusProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the frame is drawn narrow, as a rail beside the board is: its content
    /// keeps clear of the skin's corner ornaments above and below it rather than beside it, so it keeps the frame's
    /// width (<see cref="FrameSkin.NarrowContentPadding"/>).
    /// </summary>
    public bool IsNarrow
    {
        get => GetValue(IsNarrowProperty);
        set => SetValue(IsNarrowProperty, value);
    }

    /// <summary>Gets or sets the fill drawn without a skin (and the area that takes the pointer).</summary>
    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Gets or sets the edge drawn without a skin.</summary>
    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    /// <summary>Gets or sets the edge width drawn without a skin.</summary>
    public Thickness BorderThickness
    {
        get => GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    /// <summary>Gets or sets the corner radius of the fallback and of the focus ring.</summary>
    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>Gets or sets the focus ring's outer (light) band.</summary>
    public IBrush? FocusRingBrush
    {
        get => GetValue(FocusRingBrushProperty);
        set => SetValue(FocusRingBrushProperty, value);
    }

    /// <summary>Gets or sets the focus ring's inner (dark) band.</summary>
    public IBrush? FocusRingInnerBrush
    {
        get => GetValue(FocusRingInnerBrushProperty);
        set => SetValue(FocusRingInnerBrushProperty, value);
    }

    /// <summary>Gets the pieces the last frame drew, for tests and diagnostics.</summary>
    public IReadOnlyList<NineSlicePiece> Pieces => _pieces;

    /// <summary>
    /// Gets the padding the content is laid out with: on each side the larger of <see cref="Decorator.Padding"/> and the
    /// skin's <see cref="FrameSkin.ContentPadding"/> (its <see cref="FrameSkin.NarrowContentPadding"/> when the frame
    /// <see cref="IsNarrow"/>), so text never sits on a look's rim or corner ornaments however thick the look draws them.
    /// </summary>
    public Thickness ContentPadding
    {
        get
        {
            if (Skin is not { } skin)
            {
                return Padding;
            }

            return Larger(Padding, IsNarrow ? skin.NarrowContentPadding : skin.ContentPadding);
        }
    }

    /// <summary>Gets the picture the frame draws now, or <see langword="null"/> without a skin.</summary>
    public FrameArt? CurrentArt => Skin is { IsDisposed: false } skin
        ? FrameSkin.Choose(State, ShowsFocus, art => skin.TryGet(art, out _))
        : null;

    /// <inheritdoc/>
    public bool HitTest(Point point) => (Background is not null || Skin is not null) && new Rect(Bounds.Size).Contains(point);

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Size size = Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        if (Skin is { IsDisposed: false } skin)
        {
            DrawSkin(context, skin, size);
        }
        else
        {
            DrawFallback(context, size);
        }

        if (ShowsFocus)
        {
            DrawFocusRing(context, size);
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => LayoutHelper.MeasureChild(Child, availableSize, ContentPadding);

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize) => LayoutHelper.ArrangeChild(Child, finalSize, ContentPadding);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == FocusRingBrushProperty || change.Property == FocusRingInnerBrushProperty)
        {
            _ringPen = null;
            _innerPen = null;
            _glowPen = null;
        }
    }

    private static Thickness Larger(Thickness a, Thickness b) =>
        new(Math.Max(a.Left, b.Left), Math.Max(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

    private static CornerRadius Grow(CornerRadius radius, double by) => new(
        Math.Max(0, radius.TopLeft + by),
        Math.Max(0, radius.TopRight + by),
        Math.Max(0, radius.BottomRight + by),
        Math.Max(0, radius.BottomLeft + by));

    private static void DrawPiece(DrawingContext context, IImage image, NineSlicePiece piece)
    {
        if (!piece.IsTiled)
        {
            context.DrawImage(image, piece.Source, piece.Destination);
            return;
        }

        // Repeat the piece at its own size; the last repeat in each direction takes only the part that fits. That keeps
        // the repeats inside the piece without a clip, whose smoothed edge would show as a line around it.
        Rect destination = piece.Destination;
        Size tile = piece.Tile;
        for (double y = destination.Top; y < destination.Bottom - 0.01; y += tile.Height)
        {
            double height = Math.Min(tile.Height, destination.Bottom - y);
            for (double x = destination.Left; x < destination.Right - 0.01; x += tile.Width)
            {
                double width = Math.Min(tile.Width, destination.Right - x);
                var source = new Rect(
                    piece.Source.X,
                    piece.Source.Y,
                    piece.Source.Width * (width / tile.Width),
                    piece.Source.Height * (height / tile.Height));
                context.DrawImage(image, source, new Rect(x, y, width, height));
            }
        }
    }

    private void DrawSkin(DrawingContext context, FrameSkin skin, Size size)
    {
        double pixelScale = UiScaleHost.DevicePixelsPerUnit(this);
        if (_piecesKey.Size != size || !ReferenceEquals(_piecesKey.Skin, skin) || Math.Abs(_piecesKey.PixelScale - pixelScale) > 0.0001)
        {
            var imageSize = new Size(skin.ImageSize.Width, skin.ImageSize.Height);
            _pieces = NineSlice.Layout(imageSize, skin.Insets, skin.Scale, size, skin.Edges, skin.Center, pixelScale);
            _piecesKey = (size, skin, pixelScale);
        }

        IImage image = skin.ImageFor(State, ShowsFocus);
        using (context.PushTransform(Matrix.CreateTranslation(DeviceAlignment(pixelScale))))
        {
            foreach (NineSlicePiece piece in _pieces)
            {
                // The pieces keep hard edges, so each device pixel belongs to exactly one of them. A frame that moves (a
                // scrolled page, a card that pops) is not drawn again and can land between device pixels; smoothed edges
                // would then let what lies behind the frame show as faint lines between its pieces.
                using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = NineSlice.FilterFor(piece, pixelScale), EdgeMode = EdgeMode.Aliased }))
                {
                    DrawPiece(context, image, piece);
                }
            }
        }
    }

    // The pieces are cut on whole device pixels from the frame's origin, so they meet without a seam only when the origin
    // itself is on a whole device pixel. Layout rounds to whole layout units, which at a UI scale other than 1 fall
    // between device pixels: the skin is then drawn shifted by under one device pixel, onto the grid. Under any other
    // transform (a tile's pop, a turning board) the skin stays where it is laid out.
    private Vector DeviceAlignment(double pixelScale)
    {
        if (TopLevel.GetTopLevel(this) is not { } top || this.TransformToVisual(top) is not { } toTop || Math.Abs(toTop.M12) > 1e-9 || Math.Abs(toTop.M21) > 1e-9)
        {
            return default;
        }

        double scaleX = toTop.M11 * top.RenderScaling;
        double scaleY = toTop.M22 * top.RenderScaling;
        if (Math.Abs(scaleX - pixelScale) > 0.001 || Math.Abs(scaleY - pixelScale) > 0.001)
        {
            return default;
        }

        double x = toTop.M31 * top.RenderScaling;
        double y = toTop.M32 * top.RenderScaling;
        return new Vector((Math.Round(x) - x) / scaleX, (Math.Round(y) - y) / scaleY);
    }

    private void DrawFallback(DrawingContext context, Size size)
    {
        IBrush? background = Background;
        IBrush? border = BorderBrush;
        double thickness = Math.Max(BorderThickness.Left, Math.Max(BorderThickness.Top, Math.Max(BorderThickness.Right, BorderThickness.Bottom)));
        if (background is null && (border is null || thickness <= 0))
        {
            return;
        }

        Pen? pen = border is not null && thickness > 0 ? new Pen(border, thickness) : null;
        Rect rect = new Rect(size).Deflate(thickness / 2);
        context.DrawRectangle(background, pen, new RoundedRect(rect, CornerRadius));
    }

    private void DrawFocusRing(DrawingContext context, Size size)
    {
        IBrush outer = FocusRingBrush ?? Brushes.White;
        IBrush inner = FocusRingInnerBrush ?? Brushes.Black;
        _ringPen ??= new Pen(outer, FocusRingWidth);
        _innerPen ??= new Pen(inner, FocusRingInnerWidth);
        _glowPen ??= new Pen(outer, FocusGlowWidth);
        CornerRadius radius = CornerRadius;
        var ring = new RoundedRect(new Rect(size).Inflate(FocusRingOffset), Grow(radius, FocusRingOffset));
        double innerOffset = FocusRingOffset - ((FocusRingWidth + FocusRingInnerWidth) / 2);
        var innerRing = new RoundedRect(new Rect(size).Inflate(innerOffset), Grow(radius, innerOffset));
        using (context.PushOpacity(FocusGlowOpacity))
        {
            context.DrawRectangle(null, _glowPen, ring);
        }

        context.DrawRectangle(null, _ringPen, ring);
        context.DrawRectangle(null, _innerPen, innerRing);
    }
}
