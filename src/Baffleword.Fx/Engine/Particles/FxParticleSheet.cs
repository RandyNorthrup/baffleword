// <copyright file="FxParticleSheet.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using Baffleword.Fx.Scenes;
using SkiaSharp;

/// <summary>
/// A scene's particle sheet, decoded: equal frames in a grid, read in reading order, that the scene's sheet particles
/// are drawn from in their own colors. An engine copies the frames into its atlas when it is created, so the sheet
/// can be freed once the engines using it exist; the scene's textures own it.
/// </summary>
public sealed class FxParticleSheet : IDisposable
{
    private FxParticleSheet(SKImage image, int columns, int rows)
    {
        Image = image;
        Columns = columns;
        Rows = rows;
    }

    /// <summary>Gets the decoded sheet.</summary>
    public SKImage Image { get; }

    /// <summary>Gets the number of frames across.</summary>
    public int Columns { get; }

    /// <summary>Gets the number of frames down.</summary>
    public int Rows { get; }

    /// <summary>Gets the number of frames.</summary>
    public int FrameCount => Columns * Rows;

    /// <summary>Gets a frame's width in pixels.</summary>
    public int FrameWidth => Image.Width / Columns;

    /// <summary>Gets a frame's height in pixels.</summary>
    public int FrameHeight => Image.Height / Rows;

    /// <summary>
    /// Decodes a sheet and checks that it divides into its grid.
    /// </summary>
    /// <param name="encoded">The sheet's encoded bytes (a PNG).</param>
    /// <param name="columns">The frames across.</param>
    /// <param name="rows">The frames down.</param>
    /// <returns>The sheet; the caller owns it.</returns>
    /// <exception cref="InvalidDataException">The bytes don't decode, or the picture doesn't divide into the grid.</exception>
    public static FxParticleSheet Decode(byte[] encoded, int columns, int rows)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        SKImage image = SceneTextures.DecodeToRaster(SKImage.FromEncodedData(encoded)) ?? throw new InvalidDataException("The particle sheet does not decode.");
        if (image.Width % columns != 0 || image.Height % rows != 0)
        {
            int width = image.Width;
            int height = image.Height;
            image.Dispose();
            throw new InvalidDataException($"The {width} x {height} particle sheet does not divide into {columns} x {rows} frames.");
        }

        return new FxParticleSheet(image, columns, rows);
    }

    /// <summary>
    /// Gets where a frame is on the sheet.
    /// </summary>
    /// <param name="frame">The frame, counted from 0 in reading order.</param>
    /// <returns>The frame's pixels.</returns>
    public SKRectI FrameRect(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        int column = frame % Columns;
        int row = frame / Columns;
        return SKRectI.Create(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight);
    }

    /// <inheritdoc/>
    public void Dispose() => Image.Dispose();
}
