// <copyright file="ArcadeSession.Adventure.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <content>Delayed and board-wide effects of collectible tiles.</content>
public sealed partial class ArcadeSession
{
    private string? _escapeWord;
    private TimeSpan _icicleUntil;
    private TimeSpan _boulderUntil;

    /// <summary>Gets a value indicating whether the next word will pull the board's coins and gems.</summary>
    public bool MagnetArmed { get; private set; }

    /// <summary>Gets the row threatened by a rolling boulder.</summary>
    public int? BoulderRow { get; private set; }

    /// <summary>Brushes one layer of sand off a visible square.</summary>
    /// <param name="square">The tile touched by the player.</param>
    /// <returns>Remaining layers, or null when the square cannot be dug.</returns>
    public int? DigSand(TilePosition square)
    {
        if (IsOver || !Board.Contains(square) || Board.IsCovered(square) || Board.IsSubmerged(square) || !Board.TileAt(square).Has("buried-sand"))
        {
            return null;
        }

        ArcadeTile tile = Board.TileAt(square);
        int remaining = Math.Max(0, tile.ModifierState.Charges - 1);
        Board.Replace(square, remaining == 0 ? tile with { Modifier = null, ModifierState = default } : tile with { ModifierState = tile.ModifierState with { Charges = remaining } });
        if (remaining == 0)
        {
            RefreshBoardPrompts();
        }

        return remaining;
    }

    private void OpenLastRoute(List<AppliedModifierEffect> effects)
    {
        if (Rules.MinimumWords == 0 || IsOver || !Board.Tiles.Any(tile => tile.CanOpenForRoute))
        {
            return;
        }

        GameBoard visible = Board.ToGameBoard();
        if (_escapeWord is not null && !_found.Contains(_escapeWord) && WordPathFinder.TryFind(visible, _escapeWord, out _))
        {
            return;
        }

        _escapeWord = _solver.Solve(visible, Rules.MinimumWordLength).FirstOrDefault(word => !_found.Contains(word));
        if (_escapeWord is not null)
        {
            return;
        }

        // Recover only the squares needed by a real word. Water, visitors and temporary stuns retain their timers.
        GameBoard underneath = Board.ToGameBoard(openHazards: true);
        TilePosition[]? best = null;
        foreach (string word in _solver.Solve(underneath, Rules.MinimumWordLength).Where(word => !_found.Contains(word)).OrderBy(word => word.Length).ThenBy(word => word, StringComparer.Ordinal))
        {
            if (!WordPathFinder.TryFind(underneath, word, out IReadOnlyList<BoardCell> route))
            {
                continue;
            }

            TilePosition[] blocked = [.. route.Select(cell => new TilePosition(cell.Row, cell.Column)).Where(square => !Board.CanTrace(square)).Distinct()];
            if (blocked.Length == 0 || (best is not null && blocked.Length >= best.Length))
            {
                continue;
            }

            best = blocked;
            _escapeWord = word;
            if (best.Length == 1)
            {
                break;
            }
        }

        foreach (TilePosition square in best ?? [])
        {
            ClearModifierEffect clear = new(square);
            ApplyToBoard(clear);
            effects.Add(new AppliedModifierEffect(square, "board", ModifierTrigger.Tick, new AdventureActionEffect(square, "path-opened"), true));
        }
    }

    private void ApplyMagnet(IReadOnlyList<TilePosition> path, string word, ArcadeTile[] tiles, List<TilePosition> burst, List<AppliedModifierEffect> effects, ref TimeSpan added)
    {
        bool collect = MagnetArmed;
        MagnetArmed = tiles.Any(tile => tile.Has("magnet"));
        if (!collect)
        {
            return;
        }

        foreach (TilePosition square in Board.Positions.Where(p => !path.Contains(p)))
        {
            ArcadeTile tile = Board.TileAt(square);
            if (tile.Modifier is not { Id: "coin" or "gem" } collectible)
            {
                continue;
            }

            foreach (ModifierEffect effect in collectible.OnUsed(Context(square, tile, path, word)))
            {
                effects.Add(Apply(square, collectible, ModifierTrigger.Used, effect, ref added));
            }

            burst.Add(square);
        }
    }

    private bool FollowBoulder(IReadOnlyList<TilePosition> path, ArcadeTile[] tiles)
    {
        bool escaped = BoulderRow is { } row && path.All(p => p.Row != row);
        if (escaped)
        {
            BoulderRow = null;
            AddScore(220);
            CoinsEarned += 4;
        }

        if (BoulderRow is null && tiles.Any(tile => tile.Has("golden-idol")))
        {
            BoulderRow = path[^1].Row;
            _boulderUntil = WeatherTime + TimeSpan.FromSeconds(7);
        }

        return escaped;
    }

    private void AdvanceAdventureHazards(List<AppliedModifierEffect> effects)
    {
        if (Board.IcicleColumn is { } column && WeatherTime >= _icicleUntil)
        {
            Board.IcicleColumn = null;
            var square = new TilePosition(0, column);
            effects.Add(new AppliedModifierEffect(square, "icicle", ModifierTrigger.Tick, new AdventureActionEffect(square, "ice-cleared"), true));
        }

        if (BoulderRow is not { } row || WeatherTime < _boulderUntil)
        {
            return;
        }

        BoulderRow = null;
        foreach (TilePosition square in Board.Positions.Where(p => p.Row == row && Board.TileAt(p).Modifier is null).Take(2))
        {
            var stone = new PlaceModifierEffect(square, "stone");
            effects.Add(new AppliedModifierEffect(square, "golden-idol", ModifierTrigger.Tick, stone, ApplyToBoard(stone)));
        }
    }
}
