// <copyright file="AnchorChainBorder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Baffleword.App.Effects;
using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// The Anchor's chain border round the board, drawn from the pieces <see cref="AnchorChainLayout"/> cuts from its sheet's
/// one frame. The sheet comes from the arcade's sprites (<see cref="ArcadeScope"/>); a level that has let its pack go
/// draws nothing. Its own render transform and opacity carry the drop.
/// </summary>
public sealed class AnchorChainBorder : Control
{
    /// <summary>Defines the <see cref="Layout"/> property.</summary>
    public static readonly StyledProperty<AnchorChainFrame?> LayoutProperty =
        AvaloniaProperty.Register<AnchorChainBorder, AnchorChainFrame?>(nameof(Layout));

    private SpriteSheet? _sheet;

    static AnchorChainBorder()
    {
        AffectsRender<AnchorChainBorder>(LayoutProperty);
    }

    /// <summary>Gets or sets the border laid out round the board, in this control's coordinates.</summary>
    public AnchorChainFrame? Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The drawing context owns a custom draw operation and disposes it.")]
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Layout is not { Pieces.Count: > 0 } layout || Sheet() is not { } sheet)
        {
            return;
        }

        context.Custom(new ChainDraw(new Rect(Bounds.Size), sheet, layout));
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ArcadeScope.SpritesProperty)
        {
            _sheet = null;
            InvalidateVisual();
        }
    }

    // The sheet, found again once a level's pack that held it has been let go and taken again.
    private SpriteSheet? Sheet()
    {
        if (_sheet is null || _sheet.IsDisposed)
        {
            _sheet = ArcadeScope.GetSprites(this) is { } sprites && sprites.TryGet(AnchorChainLayout.Sheet, out SpriteSheet? sheet) ? sheet : null;
        }

        return _sheet;
    }

    private sealed class ChainDraw(Rect bounds, SpriteSheet sheet, AnchorChainFrame layout) : ICustomDrawOperation
    {
        public Rect Bounds { get; } = bounds;

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => false;

        public override bool Equals(object? obj) => ReferenceEquals(this, obj);

        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        public void Dispose()
        {
        }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using ISkiaSharpApiLease lease = feature.Lease();
            foreach (AnchorChainPiece piece in layout.Pieces)
            {
                sheet.DrawRegion(lease.SkCanvas, 0, ToSkia(piece.Source), ToSkia(piece.Destination));
            }
        }

        private static SKRect ToSkia(Rect rect) => new((float)rect.Left, (float)rect.Top, (float)rect.Right, (float)rect.Bottom);
    }
}
