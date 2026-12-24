// <copyright file="NineSlice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Media.Imaging;
using Baffleword.App.Looks;

/// <summary>
/// The geometry of a 9-slice frame: the image is cut at its insets into four corners, four edges and a center. The
/// corners keep their size (the insets divided by the image's scale, so 2x art is drawn at half its pixel size); the
/// edges fill along their length and the center fills both ways, stretching or tiling. A frame too small for its
/// corners shrinks every corner by the same factor, so they keep their shape and meet. Every cut lands on a device
/// pixel, so neighboring pieces share an edge exactly: no seams, no overlap, crisp at any display scale. A tiled
/// piece repeats at the art's own size rounded to whole device pixels, so its repeats meet without a seam too.
/// </summary>
public static class NineSlice
{
    /// <summary>The most repeats a tiled piece draws; a piece that would need more is stretched instead.</summary>
    public const int MaxTiles = 400;

    // Half size, less a hair for floating-point error in the snapped lengths.
    private const double HalfSize = 0.5 - 1e-6;

    /// <summary>
    /// Cuts a frame into its pieces.
    /// </summary>
    /// <param name="imageSize">The image's size in pixels.</param>
    /// <param name="insets">The corner insets in image pixels.</param>
    /// <param name="scale">Image pixels per device-independent pixel (2 for art drawn at 2x).</param>
    /// <param name="size">The frame's size in device-independent pixels.</param>
    /// <param name="edges">How the edges fill along their length.</param>
    /// <param name="center">How the center fills.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel; every cut is snapped to a device pixel.</param>
    /// <returns>The pieces to draw, row by row; pieces with nothing to show are left out.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A scale is not positive and finite.</exception>
    public static IReadOnlyList<NineSlicePiece> Layout(Size imageSize, Thickness insets, double scale, Size size, FrameFill edges, FrameFill center, double pixelScale)
    {
        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The image scale must be positive.");
        }

        if (!double.IsFinite(pixelScale) || pixelScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelScale), pixelScale, "The pixel scale must be positive.");
        }

        if (size.Width <= 0 || size.Height <= 0 || imageSize.Width <= 0 || imageSize.Height <= 0)
        {
            return [];
        }

        double shrink = CornerShrink(insets, scale, size);
        double left = insets.Left / scale * shrink;
        double top = insets.Top / scale * shrink;
        double right = insets.Right / scale * shrink;
        double bottom = insets.Bottom / scale * shrink;

        double width = Snap(size.Width, pixelScale);
        double height = Snap(size.Height, pixelScale);
        double x1 = Math.Min(Snap(left, pixelScale), width);
        double x2 = Math.Max(x1, Snap(size.Width - right, pixelScale));
        double y1 = Math.Min(Snap(top, pixelScale), height);
        double y2 = Math.Max(y1, Snap(size.Height - bottom, pixelScale));
        double[] xs = [0, x1, Math.Min(x2, width), width];
        double[] ys = [0, y1, Math.Min(y2, height), height];
        double[] sxs = [0, insets.Left, imageSize.Width - insets.Right, imageSize.Width];
        double[] sys = [0, insets.Top, imageSize.Height - insets.Bottom, imageSize.Height];

        List<NineSlicePiece> pieces = new(9);
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                var source = new Rect(sxs[column], sys[row], sxs[column + 1] - sxs[column], sys[row + 1] - sys[row]);
                var destination = new Rect(xs[column], ys[row], xs[column + 1] - xs[column], ys[row + 1] - ys[row]);
                if (source.Width <= 0 || source.Height <= 0 || destination.Width <= 0 || destination.Height <= 0)
                {
                    continue;
                }

                var region = (NineSliceRegion)((row * 3) + column);
                Size tile = TileFor(region, source, destination, shrink / scale, edges, center, pixelScale);
                pieces.Add(new NineSlicePiece(region, source, destination, tile));
            }
        }

        return pieces;
    }

    /// <summary>
    /// Gets the factor every corner shrinks by so the corners fit the frame: 1 when they fit, less when the frame is
    /// narrower or shorter than its two corners together.
    /// </summary>
    /// <param name="insets">The corner insets in image pixels.</param>
    /// <param name="scale">Image pixels per device-independent pixel.</param>
    /// <param name="size">The frame's size in device-independent pixels.</param>
    /// <returns>The factor, from 0 to 1.</returns>
    public static double CornerShrink(Thickness insets, double scale, Size size)
    {
        double across = (insets.Left + insets.Right) / scale;
        double down = (insets.Top + insets.Bottom) / scale;
        double shrink = 1;
        if (across > size.Width)
        {
            shrink = Math.Min(shrink, size.Width / across);
        }

        if (down > size.Height)
        {
            shrink = Math.Min(shrink, size.Height / down);
        }

        return Math.Max(0, shrink);
    }

    /// <summary>
    /// Chooses how a piece's art is filtered: plain linear filtering while the art is drawn at half its size or larger
    /// (each device pixel then covers at most two art pixels each way, which one linear sample averages), and linear
    /// filtering over mipmaps when it is shrunk further. 2x art drawn at 1x is exactly half size, the common case.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel.</param>
    /// <returns>The interpolation mode.</returns>
    public static BitmapInterpolationMode FilterFor(NineSlicePiece piece, double pixelScale)
    {
        Size drawn = piece.IsTiled ? piece.Tile : piece.Destination.Size;
        double across = piece.Source.Width > 0 ? drawn.Width * pixelScale / piece.Source.Width : 1;
        double down = piece.Source.Height > 0 ? drawn.Height * pixelScale / piece.Source.Height : 1;
        return Math.Min(across, down) >= HalfSize
            ? BitmapInterpolationMode.LowQuality
            : BitmapInterpolationMode.MediumQuality;
    }

    /// <summary>
    /// Snaps a length from the frame's origin to the nearest device pixel.
    /// </summary>
    /// <param name="value">The length in device-independent pixels.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel.</param>
    /// <returns>The snapped length.</returns>
    public static double Snap(double value, double pixelScale) => Math.Round(value * pixelScale, MidpointRounding.AwayFromZero) / pixelScale;

    private static Size TileFor(NineSliceRegion region, Rect source, Rect destination, double pixelsToUnits, FrameFill edges, FrameFill center, double pixelScale)
    {
        // A repeat keeps the art's own size (shrunk with the corners) along the tiled direction(s) and fills the piece
        // across. It is a whole number of device pixels, so the repeats meet on a pixel boundary: a repeat half a pixel
        // long would blend each seam with what lies behind the frame.
        Size natural = new(WholePixels(source.Width * pixelsToUnits, pixelScale), WholePixels(source.Height * pixelsToUnits, pixelScale));
        Size tile = region switch
        {
            NineSliceRegion.Top or NineSliceRegion.Bottom when edges == FrameFill.Tile => new Size(natural.Width, destination.Height),
            NineSliceRegion.Left or NineSliceRegion.Right when edges == FrameFill.Tile => new Size(destination.Width, natural.Height),
            NineSliceRegion.Center when center == FrameFill.Tile => natural,
            _ => default,
        };
        if (tile.Width <= 0 || tile.Height <= 0)
        {
            return default;
        }

        double repeats = Math.Ceiling(destination.Width / tile.Width) * Math.Ceiling(destination.Height / tile.Height);
        return repeats > MaxTiles ? default : tile;
    }

    // A length rounded to the nearest whole number of device pixels, and at least one.
    private static double WholePixels(double length, double pixelScale) => Math.Max(1 / pixelScale, Snap(length, pixelScale));
}
