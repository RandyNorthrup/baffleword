// <copyright file="Readability.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Media;
using SkiaSharp;

/// <summary>
/// Pixel measurements of a tile letter in two renders of the same board, one with the path trail and one without:
/// whether the letter's pixels survive the trail, whether the trail really runs beneath the letter, and how the
/// letter contrasts with what surrounds it over the trail.
/// </summary>
internal static class Readability
{
    // A pixel within this distance (max channel difference) of the letter fill counts as a letter pixel.
    private const int GlyphTolerance = 48;

    // A pixel that changes by more than this between the renders shows the trail.
    private const int TrailThreshold = 30;

    // The ring just outside the letter where its halo is, and the reach beyond which only the trail can change pixels.
    private const int RingRadius = 2;
    private const int HaloReach = 5;

    /// <summary>
    /// Measures one tile.
    /// </summary>
    /// <param name="withoutTrail">The render without the trail.</param>
    /// <param name="withTrail">The same render with the trail.</param>
    /// <param name="tile">The tile face in window pixels.</param>
    /// <param name="letter">The letter fill color.</param>
    /// <param name="halo">The letter halo color.</param>
    /// <param name="withoutLetter">
    /// Optionally, the render without the trail and with the letter hidden: a pixel is the letter's only where hiding the
    /// letter changes it, so a skin's own pixels near the letter's color (dark Ash under a dark letter) aren't taken
    /// for the letter's.
    /// </param>
    /// <returns>The measurements.</returns>
    public static LetterReadability Measure(SKBitmap withoutTrail, SKBitmap withTrail, Rect tile, Color letter, Color halo, SKBitmap? withoutLetter = null)
    {
        ArgumentNullException.ThrowIfNull(withoutTrail);
        ArgumentNullException.ThrowIfNull(withTrail);

        // Stay inside the face, clear of its border and corner radius.
        int inset = (int)Math.Ceiling(tile.Width * 0.14);
        int left = (int)tile.X + inset;
        int top = (int)tile.Y + inset;
        int width = (int)(tile.X + tile.Width) - inset - left;
        int height = (int)(tile.Y + tile.Height) - inset - top;
        bool[] glyph = new bool[width * height];
        int glyphPixels = 0;
        int kept = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                SKColor drawn = withoutTrail.GetPixel(left + x, top + y);
                if (Distance(drawn, letter) <= GlyphTolerance
                    && (withoutLetter is null || Distance(drawn, withoutLetter.GetPixel(left + x, top + y)) > TrailThreshold))
                {
                    glyph[(y * width) + x] = true;
                    glyphPixels++;
                    if (Distance(withTrail.GetPixel(left + x, top + y), letter) <= GlyphTolerance)
                    {
                        kept++;
                    }
                }
            }
        }

        bool[] ring = Dilate(glyph, width, height, RingRadius);
        bool[] reach = Dilate(glyph, width, height, HaloReach);
        int trailPixels = 0;
        int ringPixels = 0;
        double r = 0;
        double g = 0;
        double b = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width) + x;
                SKColor now = withTrail.GetPixel(left + x, top + y);
                if (!reach[i] && Distance(now, withoutTrail.GetPixel(left + x, top + y)) > TrailThreshold)
                {
                    trailPixels++;
                }

                if (ring[i] && !glyph[i])
                {
                    ringPixels++;
                    r += now.Red;
                    g += now.Green;
                    b += now.Blue;
                }
            }
        }

        Color surround = ringPixels == 0
            ? halo
            : Color.FromRgb((byte)Math.Round(r / ringPixels), (byte)Math.Round(g / ringPixels), (byte)Math.Round(b / ringPixels));
        return new LetterReadability(
            glyphPixels,
            glyphPixels == 0 ? 0 : kept / (double)glyphPixels,
            trailPixels,
            Wcag.ContrastRatio(letter, surround),
            surround);
    }

    /// <summary>
    /// Returns the largest channel difference between two renders, around a point.
    /// </summary>
    /// <param name="a">The first render.</param>
    /// <param name="b">The second render.</param>
    /// <param name="point">The point in window pixels.</param>
    /// <param name="radius">The half-size of the square sampled.</param>
    /// <returns>The largest difference, 0 to 255.</returns>
    public static int Difference(SKBitmap a, SKBitmap b, Point point, int radius)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        int max = 0;
        for (int y = (int)point.Y - radius; y <= (int)point.Y + radius; y++)
        {
            for (int x = (int)point.X - radius; x <= (int)point.X + radius; x++)
            {
                max = Math.Max(max, Distance(a.GetPixel(x, y), b.GetPixel(x, y)));
            }
        }

        return max;
    }

    private static int Distance(SKColor a, Color b) =>
        Math.Max(Math.Abs(a.Red - b.R), Math.Max(Math.Abs(a.Green - b.G), Math.Abs(a.Blue - b.B)));

    private static int Distance(SKColor a, SKColor b) =>
        Math.Max(Math.Abs(a.Red - b.Red), Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue)));

    private static bool[] Dilate(bool[] mask, int width, int height, int radius)
    {
        bool[] result = new bool[mask.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!mask[(y * width) + x])
                {
                    continue;
                }

                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int nx = x + dx;
                        int ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < width && ny < height && ((dx * dx) + (dy * dy)) <= radius * radius)
                        {
                            result[(ny * width) + nx] = true;
                        }
                    }
                }
            }
        }

        return result;
    }
}
