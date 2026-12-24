// <copyright file="BossArena.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// A boss level's session on a known seed, with a dictionary that takes whatever word the test traces.
/// </summary>
internal sealed class BossArena
{
    private readonly TrieDictionaryProvider _dictionary;

    private BossArena(ArcadeSession session, TrieDictionaryProvider dictionary)
    {
        Session = session;
        _dictionary = dictionary;
    }

    /// <summary>Gets the session.</summary>
    public ArcadeSession Session { get; }

    /// <summary>Gets the fight.</summary>
    public BossFight Fight => Session.Boss!;

    /// <summary>Starts a boss level's session.</summary>
    /// <param name="boss">The boss.</param>
    /// <param name="board">The board's size.</param>
    /// <param name="seed">The session's seed.</param>
    /// <returns>The arena.</returns>
    public static BossArena Start(BossDefinition boss, GameMode board = GameMode.Standard, ulong seed = 42) =>
        Start(ArcadeSessionTests.Level(timer: 150) with { Boss = boss, Board = board }, new BoardSeed(seed));

    /// <summary>Starts a session on the rules and seed given.</summary>
    /// <param name="rules">The session's rules (a boss level's).</param>
    /// <param name="seed">The session's seed.</param>
    /// <returns>The arena.</returns>
    public static BossArena Start(ArcadeSessionRules rules, BoardSeed seed)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["ZZZ"]);
        return new BossArena(new ArcadeSession(rules, seed, dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }

    /// <summary>Finds a path of plain one-letter tiles on the board, makes its letters a word, and submits it.</summary>
    /// <param name="letters">The word's length.</param>
    /// <param name="through">A condition on the path's first tile, if any.</param>
    /// <returns>The valid word's result.</returns>
    public ArcadeWordResult SubmitAWord(int letters, Func<TilePosition, bool>? through = null)
    {
        TilePosition[] path = Find(letters, through) ?? throw new InvalidOperationException($"No path of {letters} plain tiles.");
        return Submit(path);
    }

    /// <summary>Makes the path's letters a word and submits it.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The valid word's result.</returns>
    public ArcadeWordResult Submit(IReadOnlyList<TilePosition> path)
    {
        _dictionary.LoadWords([string.Concat(path.Select(square => Session.Board.TileAt(square).Face))]);
        ArcadeWordResult result = Session.Submit(path);
        result.Status.Should().Be(ArcadeWordStatus.Valid);
        return result;
    }

    /// <summary>Finds a path of plain (or flaming), traceable one-letter tiles, the first one meeting the condition when one is given.</summary>
    /// <param name="letters">The path's length.</param>
    /// <param name="through">A condition on the path's first tile, if any.</param>
    /// <returns>The path, or <see langword="null"/> when the board has none.</returns>
    public TilePosition[]? Find(int letters, Func<TilePosition, bool>? through = null)
    {
        ArcadeBoard board = Session.Board;
        bool Usable(TilePosition square) => board.TileAt(square) is { IsSelectable: true, Face.Length: 1 } tile
            && (TileFaces.IsPlain(tile) || tile.Modifier?.Id == FlamingModifier.ModifierId);
        TilePosition[]? Walk(List<TilePosition> path)
        {
            if (path.Count == letters)
            {
                return [.. path];
            }

            foreach (TilePosition next in board.NeighborsOf(path[^1]).Where(square => Usable(square) && !path.Contains(square)))
            {
                path.Add(next);
                if (Walk(path) is { } found)
                {
                    return found;
                }

                path.RemoveAt(path.Count - 1);
            }

            return null;
        }

        foreach (TilePosition start in board.Positions.Where(square => Usable(square) && (through is null || through(square))))
        {
            if (Walk([start]) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
