// <copyright file="CascadeRoller.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// The cascade re-roll: the tiles a valid word used burst, the tiles above them fall to fill the
/// gaps, and the burst dice are rolled again and drop in from above. Each die stays on the board exactly once, so the
/// letters keep the board's classic mix, and every draw comes from the session's seeded streams.
/// </summary>
/// <remarks>
/// <para>
/// <b>Order of draws.</b> The burst dice are taken in the word's order and shuffled (Fisher-Yates on the reroll
/// stream); they fill the empty squares in reading order (top row first, left to right), each rolled once (a blocked
/// face is rolled again). Each new tile then takes one draw on the spawn stream per spawn-table entry, in table order,
/// whether or not a modifier appears: a tile gets the first entry whose draw is below its chance while the board has
/// fewer than the entry's maximum. When the board then holds too few words (<see cref="BoardHealth"/>), the new tiles
/// are rolled again, in the same order, up to <see cref="BoardHealth.MaximumAttempts"/> times; from the second roll, a
/// new tile that can't be traced comes back plain, since new faces alone can't repair a board its blockers leave short.
/// </para>
/// <para>
/// Tiles that fall keep their faces, modifiers and ids; new tiles get the next ids.
/// </para>
/// </remarks>
public sealed class CascadeRoller
{
    // A die with a blocked face (only the Super Board's) is rolled again; this many tries is far beyond any real die.
    private const int MaximumFaceRolls = 16;

    private readonly IRandomSource _rerolls;
    private readonly IRandomSource _spawns;
    private readonly ModifierCatalog _modifiers;
    private readonly BoardHealth _health;
    private (TileModifier Modifier, ModifierSpawn Spawn)[] _spawnTable;

    /// <summary>
    /// Initializes a new instance of the <see cref="CascadeRoller"/> class.
    /// </summary>
    /// <param name="rerolls">The session's reroll stream (<see cref="ArcadeSeeds.RerollStream"/>).</param>
    /// <param name="spawns">The session's spawn stream (<see cref="ArcadeSeeds.SpawnStream"/>).</param>
    /// <param name="spawnTable">The modifiers that appear on new tiles.</param>
    /// <param name="modifiers">The catalog the spawn table's ids are read from.</param>
    /// <param name="health">How many words a board must hold.</param>
    /// <param name="nextTileId">The id the next new tile gets.</param>
    /// <exception cref="KeyNotFoundException">The spawn table names a modifier the catalog does not have.</exception>
    public CascadeRoller(IRandomSource rerolls, IRandomSource spawns, IEnumerable<ModifierSpawn> spawnTable, ModifierCatalog modifiers, BoardHealth health, int nextTileId)
    {
        _rerolls = rerolls ?? throw new ArgumentNullException(nameof(rerolls));
        _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
        ArgumentNullException.ThrowIfNull(spawnTable);
        ArgumentNullException.ThrowIfNull(modifiers);
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _modifiers = modifiers;
        _spawnTable = [.. spawnTable.Select(spawn => (modifiers.Get(spawn.ModifierId), spawn))];
        NextTileId = nextTileId;
    }

    /// <summary>Gets the id the next new tile gets.</summary>
    public int NextTileId { get; private set; }

    /// <summary>
    /// Gives the tiles on some squares their modifiers from the spawn table, in the order given (see the remarks).
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="squares">The squares of the new tiles.</param>
    public void Spawn(ArcadeBoard board, IReadOnlyList<TilePosition> squares)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(squares);
        foreach (TilePosition square in squares)
        {
            ArcadeTile tile = board.TileAt(square);
            TileModifier? chosen = null;
            int chosenCharges = 0;
            foreach ((TileModifier modifier, ModifierSpawn spawn) in _spawnTable)
            {
                // Every entry takes its draw, so the stream's position never depends on what appeared.
                double draw = _spawns.NextDouble();
                if (chosen is null && tile.Modifier is null && draw < spawn.Chance && board.Count(modifier.Id) < spawn.Maximum)
                {
                    chosen = modifier;
                    chosenCharges = spawn.Charges;
                }
            }

            if (chosen is not null)
            {
                board.Replace(square, tile with { Modifier = chosen, ModifierState = StateFor(chosen, chosenCharges) });
            }
        }
    }

    /// <summary>
    /// Switches the spawn table new tiles draw from (an Endless wave's), from the next spawn on. The draws stay one per
    /// tile per entry, so the same seed and moves always switch at the same draw.
    /// </summary>
    /// <param name="spawnTable">The modifiers that appear on new tiles from now on.</param>
    /// <exception cref="KeyNotFoundException">The table names a modifier the catalog does not have.</exception>
    public void UseSpawnTable(IEnumerable<ModifierSpawn> spawnTable)
    {
        ArgumentNullException.ThrowIfNull(spawnTable);
        _spawnTable = [.. spawnTable.Select(spawn => (_modifiers.Get(spawn.ModifierId), spawn))];
    }

    /// <summary>
    /// Runs a cascade: the tiles on <paramref name="burst"/> burst, the tiles above fall, and their dice drop in again.
    /// </summary>
    /// <param name="board">The board, changed in place.</param>
    /// <param name="burst">The squares of the tiles that burst, in the word's order.</param>
    /// <returns>What moved, for the screen to animate.</returns>
    /// <exception cref="ArgumentException">A square is off the board or named twice.</exception>
    public CascadeResult Cascade(ArcadeBoard board, IReadOnlyList<TilePosition> burst)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(burst);
        if (burst.Count == 0)
        {
            return CascadeResult.None;
        }

        var burstSquares = new HashSet<TilePosition>(burst);
        if (burstSquares.Count != burst.Count || burst.Any(square => !board.Contains(square)))
        {
            throw new ArgumentException("Every burst square must be on the board, once.", nameof(burst));
        }

        TileBurst[] bursts = [.. burst.Select(square => new TileBurst(board.TileAt(square).Id, square))];
        int[] dice = [.. burst.Select(square => board.TileAt(square).Die)];
        (ArcadeTile?[] layout, List<TileMove> moves, int[] lost) = Fall(board, burstSquares);

        _rerolls.Shuffle(dice.AsSpan());
        List<TilePosition> empty = EmptySquares(board, lost);
        var drops = new List<TileDrop>(empty.Count);
        for (int i = 0; i < empty.Count; i++)
        {
            TilePosition square = empty[i];
            var tile = new ArcadeTile { Id = NextTileId++, Die = dice[i], Face = RollFace(board.Dice[dice[i]]) };
            layout[square.IndexOn(board.Columns)] = tile;
            drops.Add(new TileDrop(tile.Id, square, board.GravityReversed ? -lost[square.Column] : lost[square.Column]));
        }

        foreach (TilePosition square in board.Positions)
        {
            board.Replace(square, layout[square.IndexOn(board.Columns)]!);
        }

        Spawn(board, empty);
        int healthRerolls = 0;
        while (healthRerolls < BoardHealth.MaximumAttempts && !_health.IsHealthy(board))
        {
            foreach (TilePosition square in empty)
            {
                ArcadeTile tile = board.TileAt(square);

                // New faces alone can't repair a board its new blockers leave short, so from the second roll a new tile
                // that can't be traced (ice, a vine) comes back plain.
                if (healthRerolls > 0 && !tile.IsSelectable)
                {
                    tile = tile with { Modifier = null, ModifierState = default };
                }

                board.Replace(square, tile with { Face = RollFace(board.Dice[tile.Die]) });
            }

            healthRerolls++;
        }

        return new CascadeResult(bursts, moves, drops, healthRerolls);
    }

    /// <summary>
    /// Shakes the board (the Shake consumable): the dice of every tile without a modifier are shuffled among those
    /// tiles' squares (Fisher-Yates on the reroll stream) and each is rolled, in reading order; tiles keep their ids and
    /// squares. When the board then holds too few words, those tiles are rolled again, as after a cascade.
    /// </summary>
    /// <param name="board">The board, changed in place.</param>
    /// <returns>The squares rolled again.</returns>
    public ShakeResult Shake(ArcadeBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        List<TilePosition> plain = [.. board.Positions.Where(square => board.TileAt(square).Modifier is null)];
        if (plain.Count == 0)
        {
            return ShakeResult.None;
        }

        int[] dice = [.. plain.Select(square => board.TileAt(square).Die)];
        _rerolls.Shuffle(dice.AsSpan());
        for (int i = 0; i < plain.Count; i++)
        {
            ArcadeTile tile = board.TileAt(plain[i]);
            board.Replace(plain[i], tile with { Die = dice[i], Face = RollFace(board.Dice[dice[i]]) });
        }

        int healthRerolls = 0;
        while (healthRerolls < BoardHealth.MaximumAttempts && !_health.IsHealthy(board))
        {
            foreach (TilePosition square in plain)
            {
                ArcadeTile tile = board.TileAt(square);
                board.Replace(square, tile with { Face = RollFace(board.Dice[tile.Die]) });
            }

            healthRerolls++;
        }

        return new ShakeResult(plain, healthRerolls);
    }

    private static ModifierState StateFor(TileModifier modifier, int charges) =>
        charges > 0 ? modifier.InitialState with { Charges = charges } : modifier.InitialState;

    private static (ArcadeTile?[] Layout, List<TileMove> Moves, int[] Lost) Fall(ArcadeBoard board, HashSet<TilePosition> burst)
    {
        var layout = new ArcadeTile?[board.Rows * board.Columns];
        var moves = new List<TileMove>();
        int[] lost = new int[board.Columns];
        for (int column = 0; column < board.Columns; column++)
        {
            var survivors = new List<(int Row, ArcadeTile Tile)>(board.Rows);
            for (int row = 0; row < board.Rows; row++)
            {
                var square = new TilePosition(row, column);
                if (burst.Contains(square))
                {
                    lost[column]++;
                }
                else
                {
                    survivors.Add((row, board.TileAt(square)));
                }
            }

            // The tiles that are left keep their order and fall to the bottom of the column.
            for (int i = 0; i < survivors.Count; i++)
            {
                int row = board.GravityReversed ? i : lost[column] + i;
                layout[(row * board.Columns) + column] = survivors[i].Tile;
                if (row != survivors[i].Row)
                {
                    moves.Add(new TileMove(survivors[i].Tile.Id, new TilePosition(survivors[i].Row, column), new TilePosition(row, column)));
                }
            }
        }

        return (layout, moves, lost);
    }

    private static List<TilePosition> EmptySquares(ArcadeBoard board, int[] lost)
    {
        var empty = new List<TilePosition>();
        for (int row = 0; row < board.Rows; row++)
        {
            for (int column = 0; column < board.Columns; column++)
            {
                if (board.GravityReversed ? row >= board.Rows - lost[column] : row < lost[column])
                {
                    empty.Add(new TilePosition(row, column));
                }
            }
        }

        return empty;
    }

    private string RollFace(Die die)
    {
        for (int i = 0; i < MaximumFaceRolls; i++)
        {
            string face = die.Roll(_rerolls);
            if (face.Length > 0)
            {
                return face;
            }
        }

        // Only a die of all blocked faces could get here, and no dice set has one.
        return die.Faces.First(face => face.Length > 0);
    }
}
