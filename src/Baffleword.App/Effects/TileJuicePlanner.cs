// <copyright file="TileJuicePlanner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Immutable;
using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// Plans the motion of the real board tiles for a submitted word, in step with the effects engine: an accepted word's
/// tiles hop one after another with the same stagger as the gold burst, a rejected word's tiles shake their heads
/// with the same curve as the engine's red outline, so the outline stays on its tile, and the tiles a Cipher word
/// revealed turn over one after another with the same stagger as the reveal rings. Reduced motion plans nothing.
/// Pure and deterministic; <see cref="BoardJuiceAnimator"/> samples the plan every frame onto the tiles' transforms.
/// </summary>
public static class TileJuicePlanner
{
    /// <summary>The number of keyframes sampled along a head shake.</summary>
    public const int HeadShakeSamples = 32;

    /// <summary>How long a revealed tile takes to turn over, in seconds.</summary>
    public const double RevealSeconds = 0.34;

    /// <summary>How thin a revealed tile is when its turn starts: edge-on, but never quite gone.</summary>
    public const double RevealStartScale = 0.08;

    // Matches the engine's reject wiggle decay (OverlayCurves), so tile and outline move together.
    private const double HeadShakeDecay = 6.0;
    private const double PopSeconds = 0.32;
    private const double PopBaseAmount = 0.06;
    private const double PopAmountPerIntensity = 0.04;
    private const double RevealOvershoot = 1.08;

    /// <summary>
    /// Plans the tile motion for an effect command.
    /// </summary>
    /// <param name="command">The command; only accepted and rejected words move tiles.</param>
    /// <param name="layout">The board layout used to map the command's tile rectangles back to tile indices.</param>
    /// <param name="reducedMotion">Whether reduced motion is on; when it is, nothing moves.</param>
    /// <returns>The planned motions, in word order; empty when nothing should move.</returns>
    public static ImmutableArray<TileJuice> Plan(FxCommand command, FxBoardLayout layout, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(layout);
        if (reducedMotion)
        {
            return [];
        }

        return command switch
        {
            WordAcceptedCommand accepted => PlanPops(accepted, layout),
            WordRejectedCommand rejected => PlanHeadShakes(rejected.Tiles, layout),
            TilesRevealedCommand revealed => PlanReveals(revealed.Tiles, layout),
            _ => [],
        };
    }

    /// <summary>
    /// Samples a planned motion: the tile's scale and offset a given time after the word's motion began.
    /// After its end the tile is at rest. Before its delay a revealing tile holds edge-on (its first keyframe) and any
    /// other tile is at rest. Hop and reveal segments ease in and out, so the stretch and the squash read as one soft
    /// bounce; head-shake samples are dense enough to interpolate linearly.
    /// </summary>
    /// <param name="juice">The planned motion.</param>
    /// <param name="elapsed">The time since the word's motion began (the tile's own delay is applied here).</param>
    /// <returns>The keyframe values at that time.</returns>
    public static TileJuiceKeyframe Sample(TileJuice juice, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(juice);
        ImmutableArray<TileJuiceKeyframe> keyframes = juice.Keyframes;
        double t = juice.Duration > TimeSpan.Zero ? (elapsed - juice.Delay) / juice.Duration : 1.0;
        if (juice.Kind == TileJuiceKind.Reveal && t <= 0.0 && !keyframes.IsDefaultOrEmpty)
        {
            return keyframes[0];
        }

        if (keyframes.IsDefaultOrEmpty || t <= 0.0 || t >= 1.0)
        {
            return new TileJuiceKeyframe(Math.Clamp(t, 0.0, 1.0), 1.0, 1.0, 0.0);
        }

        int next = 1;
        while (next < keyframes.Length - 1 && keyframes[next].Cue < t)
        {
            next++;
        }

        TileJuiceKeyframe a = keyframes[next - 1];
        TileJuiceKeyframe b = keyframes[next];
        double span = b.Cue - a.Cue;
        double u = span > 0.0 ? Math.Clamp((t - a.Cue) / span, 0.0, 1.0) : 1.0;
        if (juice.Kind is TileJuiceKind.Pop or TileJuiceKind.Reveal)
        {
            u = u * u * (3.0 - (2.0 * u));
        }

        return new TileJuiceKeyframe(
            t,
            a.ScaleX + ((b.ScaleX - a.ScaleX) * u),
            a.ScaleY + ((b.ScaleY - a.ScaleY) * u),
            a.OffsetX + ((b.OffsetX - a.OffsetX) * u));
    }

    /// <summary>
    /// Returns the head-shake offset at a point of the motion, the decaying sine the engine draws its outline with.
    /// </summary>
    /// <param name="progress">The progress through the motion, from 0 to 1.</param>
    /// <param name="amplitude">The peak offset in device-independent pixels.</param>
    /// <returns>The horizontal offset.</returns>
    public static double HeadShakeOffset(double progress, double amplitude)
    {
        FxOverlaySpec spec = ClassicPresets.InvalidShake.Overlay;
        double t = Math.Clamp(progress, 0.0, 1.0);
        double elapsed = t * spec.Duration;
        return amplitude * Math.Exp(-HeadShakeDecay * t) * Math.Sin(Math.Tau * spec.Frequency * elapsed);
    }

    /// <summary>
    /// Maps a tile rectangle from an effect command back to its row-major index: the tile whose center is nearest,
    /// within half a tile.
    /// </summary>
    /// <param name="layout">The board layout.</param>
    /// <param name="rect">The rectangle from the command.</param>
    /// <param name="tileIndex">The tile index when found.</param>
    /// <returns><see langword="true"/> when a tile matches.</returns>
    public static bool TryFindTile(FxBoardLayout layout, FxRect rect, out int tileIndex)
    {
        ArgumentNullException.ThrowIfNull(layout);
        FxPoint target = rect.Center;
        tileIndex = -1;
        float best = float.MaxValue;
        for (int i = 0; i < layout.Tiles.Length; i++)
        {
            FxRect tile = layout.Tiles[i];
            float dx = tile.Center.X - target.X;
            float dy = tile.Center.Y - target.Y;
            float distance = (dx * dx) + (dy * dy);
            float reach = Math.Min(tile.Width, tile.Height) / 2f;
            if (distance < best && distance <= reach * reach)
            {
                best = distance;
                tileIndex = i;
            }
        }

        return tileIndex >= 0;
    }

    private static ImmutableArray<TileJuice> PlanPops(WordAcceptedCommand accepted, FxBoardLayout layout)
    {
        double stagger = ClassicPresets.WordBurst.Overlay.Stagger;
        double amount = PopBaseAmount + (PopAmountPerIntensity * FxEngine.IntensityForWordLength(accepted.WordLength));
        ImmutableArray<TileJuiceKeyframe> keyframes =
        [
            new(0.0, 1.0, 1.0, 0.0),
            new(0.2, 1.0 - (amount * 0.6), 1.0 + amount, 0.0),
            new(0.45, 1.0 + amount, 1.0 - (amount * 0.7), 0.0),
            new(0.7, 1.0 - (amount * 0.25), 1.0 + (amount * 0.2), 0.0),
            new(1.0, 1.0, 1.0, 0.0),
        ];

        ImmutableArray<TileJuice>.Builder plan = ImmutableArray.CreateBuilder<TileJuice>(accepted.Tiles.Length);
        int order = 0;
        foreach (FxRect rect in accepted.Tiles)
        {
            if (TryFindTile(layout, rect, out int tileIndex))
            {
                plan.Add(new TileJuice(
                    tileIndex,
                    TileJuiceKind.Pop,
                    TimeSpan.FromSeconds(order * stagger),
                    TimeSpan.FromSeconds(PopSeconds),
                    keyframes));
            }

            order++;
        }

        return plan.DrainToImmutable();
    }

    private static ImmutableArray<TileJuice> PlanReveals(ImmutableArray<FxRect> tiles, FxBoardLayout layout)
    {
        // Edge-on, then open past flat and settle: the tile turns over to show the letter that was hiding.
        ImmutableArray<TileJuiceKeyframe> keyframes =
        [
            new(0.0, RevealStartScale, 1.0, 0.0),
            new(0.6, RevealOvershoot, 1.0 + ((RevealOvershoot - 1.0) / 2.0), 0.0),
            new(1.0, 1.0, 1.0, 0.0),
        ];

        ImmutableArray<TileJuice>.Builder plan = ImmutableArray.CreateBuilder<TileJuice>(tiles.Length);
        int order = 0;
        foreach (FxRect rect in tiles)
        {
            if (TryFindTile(layout, rect, out int tileIndex))
            {
                plan.Add(new TileJuice(
                    tileIndex,
                    TileJuiceKind.Reveal,
                    TimeSpan.FromSeconds(order * ClassicPresets.RevealStagger),
                    TimeSpan.FromSeconds(RevealSeconds),
                    keyframes));
            }

            order++;
        }

        return plan.DrainToImmutable();
    }

    private static ImmutableArray<TileJuice> PlanHeadShakes(ImmutableArray<FxRect> tiles, FxBoardLayout layout)
    {
        FxOverlaySpec spec = ClassicPresets.InvalidShake.Overlay;
        ImmutableArray<TileJuice>.Builder plan = ImmutableArray.CreateBuilder<TileJuice>(tiles.Length);
        foreach (FxRect rect in tiles)
        {
            if (!TryFindTile(layout, rect, out int tileIndex))
            {
                continue;
            }

            FxRect tile = layout.Tiles[tileIndex];
            double amplitude = spec.Amplitude * Math.Min(tile.Width, tile.Height);
            ImmutableArray<TileJuiceKeyframe>.Builder keyframes = ImmutableArray.CreateBuilder<TileJuiceKeyframe>(HeadShakeSamples + 1);
            for (int i = 0; i <= HeadShakeSamples; i++)
            {
                double cue = i / (double)HeadShakeSamples;
                double offset = i == HeadShakeSamples ? 0.0 : HeadShakeOffset(cue, amplitude);
                keyframes.Add(new TileJuiceKeyframe(cue, 1.0, 1.0, offset));
            }

            plan.Add(new TileJuice(
                tileIndex,
                TileJuiceKind.HeadShake,
                TimeSpan.Zero,
                TimeSpan.FromSeconds(spec.Duration),
                keyframes.MoveToImmutable()));
        }

        return plan.DrainToImmutable();
    }
}
