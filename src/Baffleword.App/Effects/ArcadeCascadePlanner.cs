// <copyright file="ArcadeCascadePlanner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Immutable;
using Baffleword.Core.Arcade;

/// <summary>
/// Plans how the Arcade board animates a change: the burst tiles pop, the tiles above fall into
/// the gaps (faster and faster), and the new tiles drop in from above the board, the lowest first, bouncing as they
/// land; a used wildcard first fades its word's letter in. A Shake wobbles the plain tiles in place. Under reduced
/// motion nothing travels: burst tiles fade away, new and shaken tiles fade in, and falling tiles are simply in their
/// new places.
/// </summary>
public static class ArcadeCascadePlanner
{
    /// <summary>How long a burst tile pops, in seconds.</summary>
    public const double PopSeconds = 0.26;

    /// <summary>How long a revealed wildcard shows and pops, in seconds.</summary>
    public const double RevealSeconds = 0.76;

    /// <summary>How long a reduced-motion fade lasts, in seconds.</summary>
    public const double FadeSeconds = 0.18;

    /// <summary>When the falls start, in seconds: once the pops have swelled.</summary>
    public const double FallDelay = 0.09;

    /// <summary>How long a Shake's wobble lasts, in seconds.</summary>
    public const double ShakeSeconds = 0.36;

    /// <summary>How long a tile takes to slide to its new square (a board turn, a swap).</summary>
    public const double SlideSeconds = 0.42;

    /// <summary>How long a spinner's flip takes.</summary>
    public const double FlipSeconds = 0.24;

    private const double FallBase = 0.14;
    private const double FallPerRow = 0.06;
    private const double DropBase = 0.3;
    private const double DropPerRow = 0.05;
    private const double DropStagger = 0.04;
    private const double DropBounceShare = 0.08;
    private const double ShakeShare = 0.06;

    /// <summary>
    /// Plans tiles moving to new squares (a board turn, a swap): each slides from where it was. Under reduced motion
    /// they fade in where they now are, with no motion.
    /// </summary>
    /// <param name="moves">The moves.</param>
    /// <param name="step">The distance between squares on screen, in pixels.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>A motion per tile that moved.</returns>
    public static ImmutableArray<ArcadeTileMotion> PlanMoves(IReadOnlyList<TileMove> moves, double step, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(moves);
        return [
            .. moves.Where(move => move.From != move.To).Select(move => reducedMotion
                ? new ArcadeTileMotion(move.TileId, ArcadeTileMotionKind.FadeIn, 0, FadeSeconds, 0, 0)
                : new ArcadeTileMotion(
                    move.TileId,
                    ArcadeTileMotionKind.Slide,
                    0,
                    SlideSeconds,
                    (move.From.Row - move.To.Row) * step,
                    (move.From.Column - move.To.Column) * step))
        ];
    }

    /// <summary>
    /// Plans spinners' flips as their letters turn; none under reduced motion, where the letter just changes.
    /// </summary>
    /// <param name="tileIds">The spinners that turned.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>A motion per spinner.</returns>
    public static ImmutableArray<ArcadeTileMotion> PlanFlips(IReadOnlyCollection<int> tileIds, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(tileIds);
        return reducedMotion ? [] : [.. tileIds.Select(id => new ArcadeTileMotion(id, ArcadeTileMotionKind.Flip, 0, FlipSeconds, 0, 0))];
    }

    /// <summary>
    /// Plans a board change.
    /// </summary>
    /// <param name="cascade">What the cascade moved (<see cref="CascadeResult.None"/> for a Shake).</param>
    /// <param name="revealedWildcards">The burst wildcards that reveal their letter before they pop.</param>
    /// <param name="shaken">The tiles a Shake rolled in place.</param>
    /// <param name="step">The distance between squares on screen, in pixels.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>A motion per tile that moves.</returns>
    public static ImmutableArray<ArcadeTileMotion> Plan(CascadeResult cascade, IReadOnlyCollection<int> revealedWildcards, IReadOnlyCollection<int> shaken, double step, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(cascade);
        ArgumentNullException.ThrowIfNull(revealedWildcards);
        ArgumentNullException.ThrowIfNull(shaken);
        ImmutableArray<ArcadeTileMotion>.Builder plan = ImmutableArray.CreateBuilder<ArcadeTileMotion>();
        foreach (int id in cascade.Burst.Select(burst => burst.TileId))
        {
            if (reducedMotion)
            {
                plan.Add(new ArcadeTileMotion(id, ArcadeTileMotionKind.FadeOut, 0, FadeSeconds, 0, 0));
            }
            else if (revealedWildcards.Contains(id))
            {
                plan.Add(new ArcadeTileMotion(id, ArcadeTileMotionKind.RevealPop, 0, RevealSeconds, 0, 0));
            }
            else
            {
                plan.Add(new ArcadeTileMotion(id, ArcadeTileMotionKind.Pop, 0, PopSeconds, 0, 0));
            }
        }

        if (!reducedMotion)
        {
            foreach (TileMove move in cascade.Moves)
            {
                plan.Add(new ArcadeTileMotion(move.TileId, ArcadeTileMotionKind.Fall, FallDelay, FallBase + (FallPerRow * move.Rows), -move.Rows * step, 0));
            }
        }

        foreach (TileDrop drop in cascade.Drops)
        {
            if (reducedMotion)
            {
                plan.Add(new ArcadeTileMotion(drop.TileId, ArcadeTileMotionKind.FadeIn, 0, FadeSeconds, 0, 0));
                continue;
            }

            // The new tiles of a column fill its top rows; the lowest lands first.
            int fromBottom = drop.Rows - 1 - drop.To.Row;
            plan.Add(new ArcadeTileMotion(
                drop.TileId,
                ArcadeTileMotionKind.Drop,
                FallDelay + (DropStagger * fromBottom),
                DropBase + (DropPerRow * drop.Rows),
                -drop.Rows * step,
                DropBounceShare * step));
        }

        foreach (int id in shaken)
        {
            plan.Add(reducedMotion
                ? new ArcadeTileMotion(id, ArcadeTileMotionKind.FadeIn, 0, FadeSeconds, 0, 0)
                : new ArcadeTileMotion(id, ArcadeTileMotionKind.Shake, 0, ShakeSeconds, 0, ShakeShare * step));
        }

        return plan.ToImmutable();
    }
}
