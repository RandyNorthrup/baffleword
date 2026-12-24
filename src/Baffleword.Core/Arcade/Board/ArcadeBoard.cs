// <copyright file="ArcadeBoard.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using Baffleword.Core.Models;

/// <summary>
/// A living arcade board: a square grid of <see cref="ArcadeTile"/>s whose tiles burst when a word uses them and are
/// replaced by a cascade (<see cref="CascadeRoller"/>). Every tile is one die of the board's dice set
/// (<see cref="GameModeConfig.Dice"/>), each die exactly once, so the letters keep the classic set's mix however long
/// the board lives.
/// </summary>
public sealed class ArcadeBoard
{
    private readonly Dictionary<TilePosition, int> _occupied = [];
    private readonly ArcadeTile[] _tiles;
    private readonly TilePosition[][] _neighbors;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeBoard"/> class.
    /// </summary>
    /// <param name="mode">The board: its size and dice.</param>
    /// <param name="tiles">The tiles in row-major order, one per die of the board's dice set.</param>
    /// <exception cref="ArgumentException">
    /// The tile count is not the board's, a die index is out of range or used twice, a face is not one of its die's
    /// faces, or two tiles share an id.
    /// </exception>
    public ArcadeBoard(GameMode mode, IEnumerable<ArcadeTile> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        GameModeConfig config = GameModeConfig.ForMode(mode);
        Mode = mode;
        Rows = config.GridSize;
        Columns = config.GridSize;
        Dice = config.Dice;
        _tiles = [.. tiles];
        Validate(_tiles);
        _neighbors = CreateNeighbors(Rows, Columns);
    }

    /// <summary>Gets the board: its size and dice.</summary>
    public GameMode Mode { get; }

    /// <summary>Gets the number of rows.</summary>
    public int Rows { get; }

    /// <summary>Gets the number of columns.</summary>
    public int Columns { get; }

    /// <summary>Gets a temporary silk bridge. Hazards still spread only to geometric neighbors.</summary>
    public (TilePosition First, TilePosition Second)? Bridge { get; internal set; }

    /// <summary>Gets the board's dice set; a tile's <see cref="ArcadeTile.Die"/> indexes it.</summary>
    public IReadOnlyList<Die> Dice { get; }

    /// <summary>Gets every tile in row-major order.</summary>
    public IReadOnlyList<ArcadeTile> Tiles => _tiles;

    /// <summary>
    /// Gets the rows under the flood's water, counted from the bottom: 0 when the board is dry, and never the top row.
    /// </summary>
    public int WaterRows { get; private set; }

    /// <summary>Gets a value indicating whether new tiles rise from below the board.</summary>
    public bool GravityReversed { get; internal set; }

    /// <summary>Gets every square in row-major order.</summary>
    public IEnumerable<TilePosition> Positions
    {
        get
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    yield return new TilePosition(row, column);
                }
            }
        }
    }

    /// <summary>Gets the column held by a fallen icicle.</summary>
    public int? IcicleColumn { get; internal set; }

    /// <summary>Gets whether two successive steps can connect for a word.</summary>
    /// <param name="from">First square.</param>
    /// <param name="to">Second square.</param>
    /// <returns>Whether the squares touch or share a web bridge.</returns>
    public bool CanConnect(TilePosition from, TilePosition to) =>
        from.IsAdjacentTo(to) || (Bridge is { } link && ((link.First == from && link.Second == to) || (link.Second == from && link.First == to)));

    /// <summary>
    /// Gets the tile on a square.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <returns>The tile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The square is off the board.</exception>
    public ArcadeTile TileAt(TilePosition position) => _tiles[IndexOf(position)];

    /// <summary>
    /// Gets a value indicating whether a square is on the board.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <returns><see langword="true"/> when the row and column are in range.</returns>
    public bool Contains(TilePosition position) =>
        position.Row >= 0 && position.Row < Rows && position.Column >= 0 && position.Column < Columns;

    /// <summary>
    /// Gets the squares around a square, diagonals included, in row-major order.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <returns>Up to eight squares.</returns>
    public IReadOnlyList<TilePosition> NeighborsOf(TilePosition position) => _neighbors[IndexOf(position)];

    /// <summary>
    /// Finds the square a tile is on.
    /// </summary>
    /// <param name="tileId">The tile's id.</param>
    /// <param name="position">The square, when the tile is on the board.</param>
    /// <returns><see langword="true"/> when a tile with that id is on the board.</returns>
    public bool TryFind(int tileId, out TilePosition position)
    {
        int index = Array.FindIndex(_tiles, tile => tile.Id == tileId);
        position = index >= 0 ? new TilePosition(index / Columns, index % Columns) : default;
        return index >= 0;
    }

    /// <summary>
    /// Counts the tiles that carry a modifier.
    /// </summary>
    /// <param name="modifierId">The modifier's id.</param>
    /// <returns>How many tiles carry it.</returns>
    public int Count(string modifierId) => _tiles.Count(tile => tile.Has(modifierId));

    /// <summary>
    /// Sets the rows under water, kept from 0 to all but the top row.
    /// </summary>
    /// <param name="rows">The rows under water.</param>
    public void SetWater(int rows) => WaterRows = Math.Clamp(rows, 0, Rows - 1);

    /// <summary>
    /// Gets whether a square is under the flood's water.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <returns>Whether it is under water.</returns>
    public bool IsSubmerged(TilePosition position) => position.Row >= Rows - WaterRows;

    /// <summary>
    /// Gets whether a word may trace the tile on a square: its modifier doesn't block it and it isn't under water.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <returns>Whether it can be traced.</returns>
    public bool CanTrace(TilePosition position) => TileAt(position).IsSelectable && !IsSubmerged(position) && !IsCovered(position);

    /// <summary>Checks if a visiting creature occupies a space.</summary>
    /// <param name="position">Board position.</param>
    /// <returns>Whether the space is occupied until the creature leaves.</returns>
    public bool IsCovered(TilePosition position) => _occupied.ContainsKey(position) || position.Column == IcicleColumn;

    /// <summary>Checks whether a creature, specifically, occupies this space.</summary>
    /// <param name="position">Board location.</param>
    /// <returns>Whether a visitor covers the square.</returns>
    public bool IsOccupied(TilePosition position) => _occupied.ContainsKey(position);

    /// <summary>
    /// Gets the board as a classic <see cref="GameBoard"/>, for the solver: each tile's face, with tiles that can't be
    /// traced (their modifier, or the water) and wildcards shown as blocked squares, so a word count on it never counts a word the board may not hold.
    /// </summary>
    /// <returns>The classic board.</returns>
    public GameBoard ToGameBoard() => ToGameBoard(openHazards: false);

    /// <summary>Builds a board view for normal solving or a route through removable hazards.</summary>
    /// <param name="openHazards">Include letters behind permanent tile hazards.</param>
    /// <returns>The word graph for the selected rules.</returns>
    internal GameBoard ToGameBoard(bool openHazards)
    {
        var cells = new BoardCell[Rows][];
        for (int row = 0; row < Rows; row++)
        {
            cells[row] = new BoardCell[Columns];
            for (int column = 0; column < Columns; column++)
            {
                ArcadeTile tile = _tiles[(row * Columns) + column];
                var square = new TilePosition(row, column);
                bool selectable = tile.IsSelectable || (openHazards && tile.CanOpenForRoute);
                bool blocked = !selectable || IsCovered(square) || IsSubmerged(square) || tile.IsWildcard || tile.Face.Length == 0;
                cells[row][column] = new BoardCell(tile.Face, row, column, blocked, tile.Has("echo"));
            }
        }

        var snapshot = new GameBoard(cells);
        if (Bridge is { } link)
        {
            snapshot.Link(snapshot[link.First.Row, link.First.Column], snapshot[link.Second.Row, link.Second.Column]);
        }

        return snapshot;
    }

    /// <summary>Adds or releases a visitor's claim to a square without uncovering another creature.</summary>
    /// <param name="square">Occupied space.</param>
    /// <param name="cover">Whether to add or release the cover.</param>
    internal void SetCover(TilePosition square, bool cover)
    {
        int count = _occupied.GetValueOrDefault(square) + (cover ? 1 : -1);
        if (count > 0)
        {
            _occupied[square] = count;
        }
        else
        {
            _occupied.Remove(square);
        }
    }

    /// <summary>
    /// Turns the board a quarter turn clockwise: the tile on (row, column) moves to (column, size - 1 - row), with its
    /// modifier and its letter upright. The water stays where it is, by row.
    /// </summary>
    /// <returns>Every tile's move, in reading order of where it came from.</returns>
    internal IReadOnlyList<TileMove> TurnClockwise()
    {
        var turned = new ArcadeTile[_tiles.Length];
        var moves = new List<TileMove>(_tiles.Length);
        foreach (TilePosition from in Positions)
        {
            var to = new TilePosition(from.Column, Rows - 1 - from.Row);
            ArcadeTile tile = TileAt(from);
            turned[IndexOf(to)] = tile;
            moves.Add(new TileMove(tile.Id, from, to));
        }

        Array.Copy(turned, _tiles, _tiles.Length);
        return moves;
    }

    /// <summary>Moves the tiles one step around an ordered ring of squares.</summary>
    /// <param name="squares">Distinct squares in movement order.</param>
    /// <returns>The moves for rendering.</returns>
    internal IReadOnlyList<TileMove> Cycle(IReadOnlyList<TilePosition> squares)
    {
        if (squares.Count < 2 || squares.Distinct().Count() != squares.Count || squares.Any(square => !Contains(square)))
        {
            return [];
        }

        ArcadeTile[] before = [.. squares.Select(TileAt)];
        var moves = new List<TileMove>(before.Length);
        for (int i = 0; i < before.Length; i++)
        {
            TilePosition to = squares[(i + 1) % squares.Count];
            Replace(to, before[i]);
            moves.Add(new TileMove(before[i].Id, squares[i], to));
        }

        return moves;
    }

    /// <summary>
    /// Swaps two tiles, each with its modifier.
    /// </summary>
    /// <param name="first">One square.</param>
    /// <param name="second">The other.</param>
    /// <returns>The two moves.</returns>
    internal IReadOnlyList<TileMove> Swap(TilePosition first, TilePosition second)
    {
        ArcadeTile one = TileAt(first);
        ArcadeTile other = TileAt(second);
        _tiles[IndexOf(first)] = other;
        _tiles[IndexOf(second)] = one;
        return [new TileMove(one.Id, first, second), new TileMove(other.Id, second, first)];
    }

    /// <summary>
    /// Replaces the tile on a square.
    /// </summary>
    /// <param name="position">The square.</param>
    /// <param name="tile">The new tile.</param>
    internal void Replace(TilePosition position, ArcadeTile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        _tiles[IndexOf(position)] = tile;
    }

    private static TilePosition[][] CreateNeighbors(int rows, int columns)
    {
        var neighbors = new TilePosition[rows * columns][];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var around = new List<TilePosition>(8);
                for (int r = Math.Max(0, row - 1); r <= Math.Min(rows - 1, row + 1); r++)
                {
                    for (int c = Math.Max(0, column - 1); c <= Math.Min(columns - 1, column + 1); c++)
                    {
                        if (r != row || c != column)
                        {
                            around.Add(new TilePosition(r, c));
                        }
                    }
                }

                neighbors[(row * columns) + column] = [.. around];
            }
        }

        return neighbors;
    }

    private int IndexOf(TilePosition position)
    {
        if (!Contains(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, string.Create(CultureInfo.InvariantCulture, $"The square is off the {Rows} x {Columns} board."));
        }

        return position.IndexOn(Columns);
    }

    private void Validate(ArcadeTile[] tiles)
    {
        if (tiles.Length != Rows * Columns)
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"A {Mode} board has {Rows * Columns} tiles, not {tiles.Length}."), nameof(tiles));
        }

        var dice = new HashSet<int>();
        var ids = new HashSet<int>();
        foreach (ArcadeTile? tile in tiles)
        {
            if (tile is null)
            {
                throw new ArgumentException("A square has no tile.", nameof(tiles));
            }

            if (tile.Die < 0 || tile.Die >= Dice.Count || !dice.Add(tile.Die))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Die {tile.Die} is out of range or on the board twice."), nameof(tiles));
            }

            if (!Dice[tile.Die].Faces.Contains(tile.Face, StringComparer.Ordinal))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Die {tile.Die} has no face '{tile.Face}'."), nameof(tiles));
            }

            if (!ids.Add(tile.Id))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Two tiles share the id {tile.Id}."), nameof(tiles));
            }
        }
    }
}
