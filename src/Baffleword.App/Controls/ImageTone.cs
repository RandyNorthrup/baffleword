// <copyright file="ImageTone.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

/// <summary>
/// Tones a picture down: a locked world's thumbnail on the Arcade hub is shown muted, with a dark scene lifted so
/// the player can still see what is waiting there.
/// </summary>
public static class ImageTone
{
    /// <summary>The share of its color a muted picture keeps.</summary>
    public const double ColorKept = 0.3;

    /// <summary>The average brightness (0 to 1) a darker picture is lifted toward.</summary>
    public const double LiftedBrightness = 0.41;

    // The strongest lift: past this, a nearly black picture shows its noise.
    private const double StrongestLift = 0.45;

    // Luma weights for the middle (green) channel and the two outer ones (red and blue, in either order): the outer two
    // share their weight, so the result doesn't depend on whether the pixels are BGRA or RGBA.
    private const double Middle = 0.7152;
    private const double Outer = (0.2126 + 0.0722) / 2;

    /// <summary>
    /// Returns a muted copy of a picture: most of its color gone, and its shadows lifted when it is dark.
    /// </summary>
    /// <param name="source">The picture.</param>
    /// <returns>The copy; the caller owns it.</returns>
    public static Bitmap Mute(Bitmap source)
    {
        ArgumentNullException.ThrowIfNull(source);
        PixelSize size = source.PixelSize;
        int stride = size.Width * 4;
        byte[] pixels = new byte[stride * size.Height];
        var target = new WriteableBitmap(size, source.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (ILockedFramebuffer frame = target.Lock())
        {
            source.CopyPixels(new PixelRect(size), frame.Address, frame.RowBytes * size.Height, frame.RowBytes);
            for (int row = 0; row < size.Height; row++)
            {
                Marshal.Copy(frame.Address + (row * frame.RowBytes), pixels, row * stride, stride);
            }

            Mute(pixels);
            for (int row = 0; row < size.Height; row++)
            {
                Marshal.Copy(pixels, row * stride, frame.Address + (row * frame.RowBytes), stride);
            }
        }

        return target;
    }

    private static void Mute(byte[] pixels)
    {
        double lift = LiftFor(pixels);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            double luma = LumaAt(pixels, i);
            if (luma <= 0)
            {
                continue;
            }

            double lifted = byte.MaxValue * Math.Pow(luma / byte.MaxValue, lift);
            double scale = lifted / luma;
            for (int channel = i; channel < i + 3; channel++)
            {
                double value = lifted + (((pixels[channel] * scale) - lifted) * ColorKept);
                pixels[channel] = (byte)Math.Clamp(Math.Round(value), 0, pixels[i + 3]);
            }
        }
    }

    // The curve that brings a dark picture's average up to the lifted brightness; 1 (no change) for a bright one.
    private static double LiftFor(byte[] pixels)
    {
        double total = 0;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            total += LumaAt(pixels, i);
        }

        double average = total / Math.Max(1, pixels.Length / 4) / byte.MaxValue;
        return average is <= 0 or >= LiftedBrightness
            ? 1
            : Math.Max(StrongestLift, Math.Log(LiftedBrightness) / Math.Log(average));
    }

    private static double LumaAt(byte[] pixels, int index) =>
        (Outer * pixels[index]) + (Middle * pixels[index + 1]) + (Outer * pixels[index + 2]);
}
