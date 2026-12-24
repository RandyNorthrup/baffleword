// <copyright file="FxBoardLayout.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// Immutable map from board tile index (row-major) to the tile's rectangle in effects-layer coordinates.
/// The view publishes it after layout so view models can raise effect events by tile index.
/// </summary>
public sealed class FxBoardLayout
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FxBoardLayout"/> class.
    /// </summary>
    /// <param name="tiles">Tile rectangles indexed by row-major tile index.</param>
    public FxBoardLayout(ImmutableArray<FxRect> tiles)
    {
        Tiles = tiles.IsDefault ? [] : tiles;
        TileSize = MeanTileSize(Tiles);
        Top = Tiles.IsEmpty ? float.NegativeInfinity : Tiles.Min(tile => tile.Y);
    }

    /// <summary>Gets a layout with no tiles; every index lookup fails.</summary>
    public static FxBoardLayout Empty { get; } = new([]);

    /// <summary>Gets the tile rectangles indexed by row-major tile index.</summary>
    public ImmutableArray<FxRect> Tiles { get; }

    /// <summary>Gets the mean tile edge length, or zero when there are no tiles.</summary>
    public float TileSize { get; }

    /// <summary>Gets the top edge of the highest tile, or negative infinity when there are no tiles.</summary>
    public float Top { get; }

    /// <summary>
    /// Builds the layout of a uniform grid.
    /// </summary>
    /// <param name="originX">The left edge of the first tile.</param>
    /// <param name="originY">The top edge of the first tile.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="tileSize">The tile edge length.</param>
    /// <param name="spacing">The gap between neighboring tiles.</param>
    /// <returns>The grid layout.</returns>
    public static FxBoardLayout Grid(float originX, float originY, int rows, int columns, float tileSize, float spacing)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rows);
        ArgumentOutOfRangeException.ThrowIfNegative(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);
        ImmutableArray<FxRect>.Builder builder = ImmutableArray.CreateBuilder<FxRect>(rows * columns);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                float x = originX + (column * (tileSize + spacing));
                float y = originY + (row * (tileSize + spacing));
                builder.Add(new FxRect(x, y, tileSize, tileSize));
            }
        }

        return new FxBoardLayout(builder.MoveToImmutable());
    }

    /// <summary>
    /// Looks up a tile rectangle.
    /// </summary>
    /// <param name="tileIndex">The row-major tile index.</param>
    /// <param name="tile">The tile rectangle when found.</param>
    /// <returns><see langword="true"/> when the index maps to a tile.</returns>
    public bool TryGetTile(int tileIndex, out FxRect tile)
    {
        if (tileIndex >= 0 && tileIndex < Tiles.Length)
        {
            tile = Tiles[tileIndex];
            return true;
        }

        tile = default;
        return false;
    }

    /// <summary>
    /// Tells whether another layout puts the same number of tiles in the same places.
    /// </summary>
    /// <param name="other">The other layout.</param>
    /// <param name="tolerance">How far apart two edges may be and still count as the same.</param>
    /// <returns><see langword="true"/> when no tile differs by more than the tolerance.</returns>
    public bool HasSameTiles(FxBoardLayout other, float tolerance)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Tiles.Length != other.Tiles.Length)
        {
            return false;
        }

        for (int i = 0; i < Tiles.Length; i++)
        {
            FxRect a = Tiles[i];
            FxRect b = other.Tiles[i];
            if (Math.Abs(a.X - b.X) > tolerance || Math.Abs(a.Y - b.Y) > tolerance
                || Math.Abs(a.Width - b.Width) > tolerance || Math.Abs(a.Height - b.Height) > tolerance)
            {
                return false;
            }
        }

        return true;
    }

    private static float MeanTileSize(ImmutableArray<FxRect> tiles)
    {
        if (tiles.Length == 0)
        {
            return 0f;
        }

        float sum = 0f;
        for (int i = 0; i < tiles.Length; i++)
        {
            sum += Math.Min(tiles[i].Width, tiles[i].Height);
        }

        return sum / tiles.Length;
    }
}
