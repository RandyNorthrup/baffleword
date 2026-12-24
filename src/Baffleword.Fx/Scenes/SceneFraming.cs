// <copyright file="SceneFraming.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// Cover-crops a master scene to a screen: the image always fills the screen, scaled as little as possible, and the
/// part shown is centered on the safe area (moved only as far as the image's edges require). A 3:2 master loses its top
/// and bottom on 16:9 and 16:10 screens and its sides on 4:3, and the safe area stays whole on all three.
/// </summary>
public static class SceneFraming
{
    // Rounding slack, in image pixels, when deciding whether the safe area or an axis is cut.
    private const float Tolerance = 0.5f;

    /// <summary>
    /// Computes the crop of a master image for a screen.
    /// </summary>
    /// <param name="imageWidth">The master's width in pixels.</param>
    /// <param name="imageHeight">The master's height in pixels.</param>
    /// <param name="safeArea">The safe area as fractions of the master.</param>
    /// <param name="screenWidth">The screen's width.</param>
    /// <param name="screenHeight">The screen's height.</param>
    /// <returns>The crop.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size is zero, negative or not finite.</exception>
    public static SceneCrop Cover(float imageWidth, float imageHeight, FxRect safeArea, float screenWidth, float screenHeight)
    {
        RequirePositive(imageWidth, nameof(imageWidth));
        RequirePositive(imageHeight, nameof(imageHeight));
        RequirePositive(screenWidth, nameof(screenWidth));
        RequirePositive(screenHeight, nameof(screenHeight));

        float scale = MathF.Max(screenWidth / imageWidth, screenHeight / imageHeight);
        float width = MathF.Min(imageWidth, screenWidth / scale);
        float height = MathF.Min(imageHeight, screenHeight / scale);
        FxRect safe = InPixels(safeArea, imageWidth, imageHeight);
        float x = Math.Clamp(safe.Center.X - (width / 2f), 0f, imageWidth - width);
        float y = Math.Clamp(safe.Center.Y - (height / 2f), 0f, imageHeight - height);
        var source = new FxRect(x, y, width, height);
        bool safeVisible = Shows(source, safeArea, imageWidth, imageHeight);
        SceneCropAxis axis = SceneCropAxis.None;
        if ((imageWidth - width) > Tolerance)
        {
            axis = SceneCropAxis.Sides;
        }
        else if ((imageHeight - height) > Tolerance)
        {
            axis = SceneCropAxis.TopAndBottom;
        }

        return new SceneCrop(source, scale, safeVisible, axis);
    }

    /// <summary>
    /// Maps a crop of the master onto another image of the same picture at a different resolution (the blurred copy
    /// or the depth map).
    /// </summary>
    /// <param name="crop">The crop of the master.</param>
    /// <param name="masterWidth">The master's width in pixels.</param>
    /// <param name="masterHeight">The master's height in pixels.</param>
    /// <param name="otherWidth">The other image's width in pixels.</param>
    /// <param name="otherHeight">The other image's height in pixels.</param>
    /// <returns>The same part of the picture, in the other image's pixels.</returns>
    public static FxRect MapTo(SceneCrop crop, float masterWidth, float masterHeight, float otherWidth, float otherHeight)
    {
        RequirePositive(masterWidth, nameof(masterWidth));
        RequirePositive(masterHeight, nameof(masterHeight));
        float sx = otherWidth / masterWidth;
        float sy = otherHeight / masterHeight;
        return new FxRect(crop.Source.X * sx, crop.Source.Y * sy, crop.Source.Width * sx, crop.Source.Height * sy);
    }

    /// <summary>
    /// Gets whether a rectangle of the master holds the whole safe area (within half a pixel of rounding).
    /// </summary>
    /// <param name="source">The rectangle of the master, in image pixels.</param>
    /// <param name="safeArea">The safe area as fractions of the master.</param>
    /// <param name="imageWidth">The master's width in pixels.</param>
    /// <param name="imageHeight">The master's height in pixels.</param>
    /// <returns>Whether the whole safe area is inside the rectangle.</returns>
    internal static bool Shows(FxRect source, FxRect safeArea, float imageWidth, float imageHeight)
    {
        FxRect safe = InPixels(safeArea, imageWidth, imageHeight);
        return safe.X >= source.X - Tolerance && safe.Y >= source.Y - Tolerance
            && safe.Right <= source.Right + Tolerance && safe.Bottom <= source.Bottom + Tolerance;
    }

    /// <summary>
    /// Throws unless a size (or a scale) is positive and finite.
    /// </summary>
    /// <param name="value">The size.</param>
    /// <param name="name">The parameter it was passed as.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is zero, negative or not finite.</exception>
    internal static void RequirePositive(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, "Sizes must be positive and finite.");
        }
    }

    private static FxRect InPixels(FxRect share, float imageWidth, float imageHeight) =>
        new(share.X * imageWidth, share.Y * imageHeight, share.Width * imageWidth, share.Height * imageHeight);
}
