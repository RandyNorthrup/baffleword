// <copyright file="TitleSpriteView.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering;
using Baffleword.App.Controls;

/// <summary>
/// One sprite on the title table: it draws its picture, resampled once per size to the box the stage arranges it in, a
/// soft glow behind it when the stage asks (the reduced-motion hint), and its live letter when it holds a tile. It answers
/// pointer hit tests only on its painted pixels (alpha at least half, grown by a few layout pixels), so a click on the
/// bare table around a prop passes through. The stage moves it for a hint through <see cref="Apply"/>.
/// </summary>
public sealed class TitleSpriteView : Control, ICustomHitTest
{
    // The painted pixels: alpha at least half, grown by about 8 layout pixels, kept as a grid of 4 x 4 source-pixel cells.
    private const byte HitAlpha = 128;
    private const int CellSize = 4;
    private const double HitGrowth = 8;
    private const int BytesPerPixel = 4;
    private const int AlphaByte = 3;

    // The reduced-motion glow: a warm halo a little larger than the sprite.
    private const double GlowReach = 0.62;
    private static readonly Color _glowColor = Color.FromRgb(0xFF, 0xE9, 0xA6);

    private readonly TextBlock? _letter;
    private HitGrid? _hitMask;
    private bool _hitMaskBuilt;
    private double _glow;

    // The picture resampled once to the size it shows at, so a frame only blends it in place: the title redraws every
    // frame while its scene's motes drift, and resampling 15 large sprites each time would cost far more.
    private Bitmap? _shown;
    private PixelSize _shownSize;

    /// <summary>
    /// Initializes a new instance of the <see cref="TitleSpriteView"/> class.
    /// </summary>
    /// <param name="piece">The sprite and its place in the title.</param>
    /// <param name="image">Its picture.</param>
    /// <param name="layoutScale">Its picture's pixels per layout pixel (its file is drawn larger than its layout box).</param>
    public TitleSpriteView(TitlePiece piece, IImage image, double layoutScale)
    {
        Piece = piece ?? throw new ArgumentNullException(nameof(piece));
        Image = image ?? throw new ArgumentNullException(nameof(image));
        LayoutScale = layoutScale;
        Focusable = false;
        ClipToBounds = false;
        RenderTransformOrigin = RelativePoint.TopLeft;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.LowQuality);
        if (piece.Letter is { } letter)
        {
            _letter = new TextBlock
            {
                Text = letter.Text,
                Classes = { "title-letter" },
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = new RotateTransform(letter.Angle),
                IsHitTestVisible = false,
            };
            LogicalChildren.Add(_letter);
            VisualChildren.Add(_letter);
        }
    }

    /// <summary>Gets the sprite and its place in the title.</summary>
    public TitlePiece Piece { get; }

    /// <summary>Gets the sprite's picture.</summary>
    public IImage Image { get; }

    /// <summary>Gets the picture's pixels per layout pixel.</summary>
    public double LayoutScale { get; }

    /// <summary>Gets the live letter on the tile the sprite holds, or <see langword="null"/>.</summary>
    public TextBlock? Letter => _letter;

    /// <summary>Gets the screen pixels per layout pixel the stage last arranged the sprite at.</summary>
    public double ScreenScale { get; private set; } = 1;

    /// <summary>Gets the base point, relative to the sprite's box, the stage last arranged it at.</summary>
    public Point BasePoint { get; private set; }

    /// <summary>Gets the keyframe the sprite shows now.</summary>
    public TitleKeyframe Keyframe { get; private set; } = TitleKeyframe.Rest;

    /// <summary>Gets the glow's opacity now, from 0 to 1.</summary>
    public double Glow => _glow;

    /// <summary>
    /// Records where the stage placed the sprite: its screen scale and its base point inside its box.
    /// </summary>
    /// <param name="screenScale">Screen pixels per layout pixel.</param>
    /// <param name="basePoint">The base point, relative to the sprite's box.</param>
    public void Place(double screenScale, Point basePoint)
    {
        ScreenScale = screenScale;
        BasePoint = basePoint;
        if (Keyframe != TitleKeyframe.Rest)
        {
            Apply(Keyframe);
        }
    }

    /// <summary>
    /// Shows the sprite at a moment of its hint: turned and squashed about its base point, moved by shares of its box,
    /// and glowing.
    /// </summary>
    /// <param name="frame">The keyframe.</param>
    public void Apply(TitleKeyframe frame)
    {
        Keyframe = frame;
        if (frame.Moves)
        {
            Size size = Bounds.Size;
            Matrix matrix = Matrix.CreateTranslation(-BasePoint.X, -BasePoint.Y)
                * Matrix.CreateScale(frame.ScaleX, frame.ScaleY)
                * Matrix.CreateRotation(Matrix.ToRadians(frame.Angle))
                * Matrix.CreateTranslation(BasePoint.X + (frame.OffsetX * size.Width), BasePoint.Y + (frame.OffsetY * size.Height));
            RenderTransform = new MatrixTransform(matrix);
        }
        else
        {
            RenderTransform = null;
        }

        // At rest the resampled picture lands pixel for pixel; turned or squashed it is sampled smoothly.
        RenderOptions.SetBitmapInterpolationMode(this, frame.Moves ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.LowQuality);

        if (Math.Abs(frame.Glow - _glow) > double.Epsilon)
        {
            _glow = frame.Glow;
            InvalidateVisual();
        }
    }

    /// <inheritdoc/>
    public bool HitTest(Point point)
    {
        Size size = Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0 || point.X < 0 || point.Y < 0 || point.X >= size.Width || point.Y >= size.Height)
        {
            return false;
        }

        if (HitMask() is not { } mask)
        {
            // A picture whose pixels can't be read (a test double) answers on its whole box.
            return true;
        }

        int row = Math.Min(mask.Rows - 1, (int)(point.Y / size.Height * mask.Rows));
        int column = Math.Min(mask.Columns - 1, (int)(point.X / size.Width * mask.Columns));
        return mask.Cells[(row * mask.Columns) + column];
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Rect box = new(Bounds.Size);
        if (_glow > 0)
        {
            var halo = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb((byte)Math.Round(150 * _glow), _glowColor.R, _glowColor.G, _glowColor.B), 0),
                    new GradientStop(Color.FromArgb((byte)Math.Round(70 * _glow), _glowColor.R, _glowColor.G, _glowColor.B), 0.55),
                    new GradientStop(Color.FromArgb(0, _glowColor.R, _glowColor.G, _glowColor.B), 1),
                },
            };
            context.DrawEllipse(halo, null, box.Center, box.Width * GlowReach, box.Height * GlowReach);
        }

        context.DrawImage(Shown(), box);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _shown?.Dispose();
        _shown = null;
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_letter is not null && Piece.Letter is { } letter)
        {
            // The letter keeps inside the middle of the tile face, clear of the claws that hold it.
            Rect face = new(
                (letter.Center.X - Piece.Item.Box.X - (letter.Size.Width / 2)) * ScreenScale,
                (letter.Center.Y - Piece.Item.Box.Y - (letter.Size.Height / 2)) * ScreenScale,
                letter.Size.Width * ScreenScale,
                letter.Size.Height * ScreenScale);
            _letter.FontSize = Math.Max(1, face.Height * 0.62);
            _letter.Arrange(face);
        }

        return finalSize;
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _letter?.Measure(Size.Infinity);
        return default;
    }

    // Grows a grid's set cells by a reach in every direction (a square neighborhood).
    private static bool[] Grow(bool[] cells, int rows, int columns, int reach)
    {
        bool[] grown = new bool[cells.Length];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (!cells[(row * columns) + column])
                {
                    continue;
                }

                for (int y = Math.Max(0, row - reach); y <= Math.Min(rows - 1, row + reach); y++)
                {
                    for (int x = Math.Max(0, column - reach); x <= Math.Min(columns - 1, column + reach); x++)
                    {
                        grown[(y * columns) + x] = true;
                    }
                }
            }
        }

        return grown;
    }

    // The picture at the device pixels the sprite shows at, resampled with high quality once per size.
    private IImage Shown()
    {
        if (Image is not Bitmap bitmap)
        {
            return Image;
        }

        double scaling = UiScaleHost.DevicePixelsPerUnit(this);
        var size = new PixelSize(Math.Max(1, (int)Math.Round(Bounds.Width * scaling)), Math.Max(1, (int)Math.Round(Bounds.Height * scaling)));
        if (_shown is null || _shownSize != size)
        {
            _shown?.Dispose();
            _shown = bitmap.CreateScaledBitmap(size, BitmapInterpolationMode.HighQuality);
            _shownSize = size;
        }

        return _shown;
    }

    // The painted-pixel grid, built from the picture once (null for a picture whose pixels can't be read).
    private HitGrid? HitMask()
    {
        if (_hitMaskBuilt)
        {
            return _hitMask;
        }

        _hitMaskBuilt = true;
        if (Image is not Bitmap bitmap || bitmap.Format is not { } format
            || (format != PixelFormats.Bgra8888 && format != PixelFormats.Rgba8888))
        {
            return null;
        }

        PixelSize pixels = bitmap.PixelSize;
        int stride = pixels.Width * BytesPerPixel;
        byte[] data = new byte[stride * pixels.Height];
        GCHandle pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(pixels), pinned.AddrOfPinnedObject(), data.Length, stride);
        }
        finally
        {
            pinned.Free();
        }

        int rows = (pixels.Height + CellSize - 1) / CellSize;
        int columns = (pixels.Width + CellSize - 1) / CellSize;
        bool[] solid = new bool[rows * columns];
        for (int y = 0; y < pixels.Height; y++)
        {
            int offset = y * stride;
            for (int x = 0; x < pixels.Width; x++)
            {
                if (data[offset + (x * BytesPerPixel) + AlphaByte] >= HitAlpha)
                {
                    solid[((y / CellSize) * columns) + (x / CellSize)] = true;
                }
            }
        }

        int reach = (int)Math.Ceiling(HitGrowth * LayoutScale / CellSize);
        _hitMask = new HitGrid(Grow(solid, rows, columns, reach), rows, columns);
        return _hitMask;
    }

    // A grid of cells, row by row.
    private sealed record HitGrid(bool[] Cells, int Rows, int Columns);
}
