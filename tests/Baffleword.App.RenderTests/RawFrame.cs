// <copyright file="RawFrame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

/// <summary>
/// A rendered frame's raw pixels, copied straight out of the headless renderer without encoding an image, so a test can
/// sample every frame of an effect that lasts a fraction of a second.
/// </summary>
internal sealed class RawFrame
{
    // A pixel whose three color channels differ by more than this in all counts as changed.
    private const int ChangeThreshold = 40;
    private const int BytesPerPixel = 4;

    // The zlib level of review captures: fast, at some cost in file size.
    private const int FastPngCompression = 1;

    private readonly byte[] _pixels;
    private readonly int _width;
    private readonly int _height;
    private readonly int _stride;
    private readonly bool _redFirst;

    private RawFrame(byte[] pixels, int width, int height, int stride, bool redFirst)
    {
        _pixels = pixels;
        _width = width;
        _height = height;
        _stride = stride;
        _redFirst = redFirst;
    }

    /// <summary>
    /// Gets the frame's width in pixels.
    /// </summary>
    public int Width => _width;

    /// <summary>
    /// Gets the frame's height in pixels.
    /// </summary>
    public int Height => _height;

    /// <summary>
    /// Renders a window and copies the frame.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The frame's pixels.</returns>
    public static RawFrame Capture(TopLevel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        using Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return Copy(frame);
    }

    /// <summary>
    /// Copies the frame a window last rendered, without rendering it again: for a caller that has just rendered the
    /// moment it wants.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The frame's pixels.</returns>
    public static RawFrame Last(TopLevel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        using Bitmap frame = window.GetLastRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        return Copy(frame);
    }

    /// <summary>
    /// Saves the frame as a PNG in <see cref="RenderHost.CaptureDirectory"/>. The PNG is written for speed (one filter,
    /// light compression): it is lossless, only larger than a fully compressed one.
    /// </summary>
    /// <param name="fileName">The PNG file name, optionally in a subfolder.</param>
    /// <returns>The saved file path.</returns>
    public string SavePng(string fileName)
    {
        string path = Path.Combine(RenderHost.CaptureDirectory, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var info = new SKImageInfo(_width, _height, _redFirst ? SKColorType.Rgba8888 : SKColorType.Bgra8888, SKAlphaType.Premul);
        GCHandle pinned = GCHandle.Alloc(_pixels, GCHandleType.Pinned);
        try
        {
            using var pixmap = new SKPixmap(info, pinned.AddrOfPinnedObject(), _stride);
            using SKData png = pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, FastPngCompression))
                ?? throw new InvalidOperationException($"The frame could not be encoded as {fileName}.");
            using FileStream file = File.Create(path);
            png.SaveTo(file);
        }
        finally
        {
            pinned.Free();
        }

        return path;
    }

    /// <summary>
    /// Gets one pixel's color. The window is opaque, so the color is too.
    /// </summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <returns>The color.</returns>
    public Color Pixel(int x, int y)
    {
        int i = (y * _stride) + (x * BytesPerPixel);
        return _redFirst
            ? Color.FromRgb(_pixels[i], _pixels[i + 1], _pixels[i + 2])
            : Color.FromRgb(_pixels[i + 2], _pixels[i + 1], _pixels[i]);
    }

    /// <summary>
    /// Gets the sum of the three color channels' differences at one pixel between this frame and another.
    /// </summary>
    /// <param name="other">The other frame, of the same window.</param>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <returns>The difference, 0 to 765.</returns>
    public int Difference(RawFrame other, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(other);
        int i = (y * _stride) + (x * BytesPerPixel);
        return Math.Abs(_pixels[i] - other._pixels[i]) + Math.Abs(_pixels[i + 1] - other._pixels[i + 1]) + Math.Abs(_pixels[i + 2] - other._pixels[i + 2]);
    }

    /// <summary>
    /// Counts the pixels in an area that differ between this frame and another of the same window.
    /// </summary>
    /// <param name="other">The other frame.</param>
    /// <param name="area">The area, in window pixels.</param>
    /// <returns>The number of changed pixels.</returns>
    public int ChangedPixels(RawFrame other, Rect area)
    {
        ArgumentNullException.ThrowIfNull(other);
        int changed = 0;
        for (int y = Math.Max(0, (int)area.Top); y < Math.Min(_height, (int)area.Bottom); y++)
        {
            for (int x = Math.Max(0, (int)area.Left); x < Math.Min(_width, (int)area.Right); x++)
            {
                int i = (y * _stride) + (x * BytesPerPixel);
                int difference = Math.Abs(_pixels[i] - other._pixels[i])
                    + Math.Abs(_pixels[i + 1] - other._pixels[i + 1])
                    + Math.Abs(_pixels[i + 2] - other._pixels[i + 2]);
                changed += difference > ChangeThreshold ? 1 : 0;
            }
        }

        return changed;
    }

    private static RawFrame Copy(Bitmap frame)
    {
        PixelSize size = frame.PixelSize;
        int stride = size.Width * BytesPerPixel;
        byte[] pixels = new byte[stride * size.Height];
        GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(size), pinned.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            pinned.Free();
        }

        return new RawFrame(pixels, size.Width, size.Height, stride, frame.Format == PixelFormats.Rgba8888);
    }
}
