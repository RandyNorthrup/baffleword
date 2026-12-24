// <copyright file="SpriteAtlas.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using System.Globalization;

/// <summary>
/// Where a trimmed sheet's frames are (the art pipeline's <c>build_sprites.py</c>): the page images, and for every frame
/// its page, its pixels' box in the page and where that box sits in the frame. A frame drawn from its box at its offset
/// lands exactly where the full grid frame would, so a trimmed sheet plays exactly as its grid did.
/// </summary>
public sealed record SpriteAtlas
{
    /// <summary>The largest page edge, in pixels: the texture size every GPU the game supports takes.</summary>
    public const int MaximumPageEdge = 4096;

    /// <summary>The numbers per frame entry: page, x, y, width, height, x in frame, y in frame.</summary>
    public const int FrameFields = 7;

    /// <summary>Gets the page images, in order.</summary>
    public ImmutableArray<SpriteAtlasPage> Pages { get; init; }

    /// <summary>
    /// Gets each frame's entry, in frame order: [page, x, y, width, height, x in frame, y in frame]. An empty frame has
    /// a width and height of 0 and draws nothing.
    /// </summary>
    public ImmutableArray<ImmutableArray<int>> Frames { get; init; }

    /// <summary>
    /// Lists every problem with the atlas for a sheet of the given frames.
    /// </summary>
    /// <param name="frameWidth">The sheet's frame width.</param>
    /// <param name="frameHeight">The sheet's frame height.</param>
    /// <param name="frameCount">The sheet's frame count.</param>
    /// <returns>The problems; empty when the atlas is usable.</returns>
    public IReadOnlyList<string> Problems(int frameWidth, int frameHeight, int frameCount)
    {
        List<string> problems = [];
        if (Pages.IsDefaultOrEmpty)
        {
            problems.Add("atlas.pages must list at least one page");
        }
        else
        {
            for (int i = 0; i < Pages.Length; i++)
            {
                SpriteAtlasPage page = Pages[i];
                if (string.IsNullOrWhiteSpace(page.File) || page.Width is < 1 or > MaximumPageEdge || page.Height is < 1 or > MaximumPageEdge)
                {
                    problems.Add(string.Create(CultureInfo.InvariantCulture, $"atlas page {i} must name its file and be 1 to {MaximumPageEdge} px a side"));
                }
            }
        }

        if (Frames.IsDefault || Frames.Length != frameCount)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"atlas.frames must give all {frameCount} frames"));
            return problems;
        }

        for (int i = 0; i < Frames.Length; i++)
        {
            if (!FrameFits(Frames[i], frameWidth, frameHeight))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"atlas frame {i + 1} must be [page, x, y, width, height, x in frame, y in frame] inside its page and its frame"));
            }
        }

        return problems;
    }

    private bool FrameFits(ImmutableArray<int> entry, int frameWidth, int frameHeight)
    {
        if (entry.IsDefault || entry.Length != FrameFields || entry.Any(value => value < 0))
        {
            return false;
        }

        (int page, int x, int y, int width, int height, int dx, int dy) = (entry[0], entry[1], entry[2], entry[3], entry[4], entry[5], entry[6]);
        if (width == 0 || height == 0)
        {
            return width == 0 && height == 0;
        }

        return !Pages.IsDefaultOrEmpty && page < Pages.Length
            && x + width <= Pages[page].Width && y + height <= Pages[page].Height
            && dx + width <= frameWidth && dy + height <= frameHeight;
    }
}
