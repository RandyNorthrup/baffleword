// <copyright file="NineSlicePiece.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;

/// <summary>
/// One piece of a 9-slice frame: the part of the image it takes and where it goes.
/// </summary>
/// <param name="Region">Which of the nine pieces it is.</param>
/// <param name="Source">The rectangle of the image, in image pixels.</param>
/// <param name="Destination">The rectangle it fills, in device-independent pixels.</param>
/// <param name="Tile">For a tiled piece, the size of one repeat; empty for a stretched piece.</param>
public readonly record struct NineSlicePiece(NineSliceRegion Region, Rect Source, Rect Destination, Size Tile)
{
    /// <summary>Gets a value indicating whether the piece repeats instead of stretching.</summary>
    public bool IsTiled => Tile.Width > 0 && Tile.Height > 0;
}
