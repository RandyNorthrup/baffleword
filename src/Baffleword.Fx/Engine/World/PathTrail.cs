// <copyright file="PathTrail.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using SkiaSharp;

/// <summary>
/// Simulation state of a glow trail: its points, the head sliding to a newly selected tile, the fade-out after
/// release and the continuous emitter at the head. The selection trail follows the player's path; a ghost trail (a
/// hint) reveals a whole path by itself, tile by tile, holds it and releases itself.
/// </summary>
internal sealed class PathTrail
{
    private const float TintSeconds = 0.1f;
    private const float HeadEmitterSize = 0.3f;

    private SKPoint[] _points = new SKPoint[16];
    private double _headSlideStart = double.NegativeInfinity;
    private double _releaseStart;
    private float _emitAccumulator;
    private int _storedCount;
    private bool _revealing;
    private double _nextRevealAt;
    private double _releaseAt = double.PositiveInfinity;

    /// <summary>Gets the number of points drawn (for a ghost trail still revealing itself, the points shown so far).</summary>
    public int Count { get; private set; }

    /// <summary>Gets a value indicating whether a ghost trail is still drawing itself or holding before its fade.</summary>
    public bool IsRevealing => _revealing;

    /// <summary>Gets the tile unit that scales the trail.</summary>
    public float Unit { get; private set; } = 1f;

    /// <summary>Gets the trail look.</summary>
    public FxTrailSpec? Spec { get; private set; }

    /// <summary>Gets the life-cycle phase.</summary>
    public TrailPhase Phase { get; private set; }

    /// <summary>Gets the tint the trail fades to after release; transparent for none.</summary>
    public SKColor ReleaseTint { get; private set; }

    /// <summary>Gets the path points.</summary>
    public ReadOnlySpan<SKPoint> Points => _points.AsSpan(0, Count);

    /// <summary>Gets a value indicating whether there is nothing to draw or simulate.</summary>
    public bool IsIdle => Phase == TrailPhase.Hidden;

    /// <summary>
    /// Follows a new path. An empty path releases the trail.
    /// </summary>
    /// <param name="spec">The trail look.</param>
    /// <param name="points">The path points.</param>
    /// <param name="unit">The tile unit.</param>
    /// <param name="now">The world time.</param>
    public void SetPath(FxTrailSpec spec, ImmutableArray<FxPoint> points, float unit, double now)
    {
        if (points.IsDefaultOrEmpty)
        {
            Release(SKColors.Transparent, now);
            return;
        }

        bool extended = Phase == TrailPhase.Active && points.Length == Count + 1 && IsPrefix(points);
        Store(spec, points, unit);
        Count = points.Length;
        _headSlideStart = extended ? now : double.NegativeInfinity;
    }

    /// <summary>
    /// Starts a ghost trail: it draws itself along the path one tile every
    /// <see cref="FxTrailSpec.RevealStepSeconds"/>, holds for <see cref="FxTrailSpec.HoldSeconds"/> once complete, then
    /// fades. With <paramref name="instant"/> (reduced motion) the whole path shows at once.
    /// </summary>
    /// <param name="spec">The trail look and timing.</param>
    /// <param name="points">The path points.</param>
    /// <param name="unit">The tile unit.</param>
    /// <param name="now">The world time.</param>
    /// <param name="instant">Whether to show the whole path at once.</param>
    public void Reveal(FxTrailSpec spec, ImmutableArray<FxPoint> points, float unit, double now, bool instant)
    {
        if (points.IsDefaultOrEmpty)
        {
            Clear();
            return;
        }

        Store(spec, points, unit);
        _revealing = true;
        _headSlideStart = double.NegativeInfinity;
        Count = instant ? points.Length : 1;
        _nextRevealAt = now + spec.RevealStepSeconds;
        _releaseAt = Count == _storedCount ? now + spec.HoldSeconds : double.PositiveInfinity;
    }

    /// <summary>
    /// Advances a ghost trail's reveal: shows the next tile when it is due, and releases the trail once it has held.
    /// </summary>
    /// <param name="now">The world time.</param>
    public void UpdateReveal(double now)
    {
        if (!_revealing || Phase != TrailPhase.Active || Spec is null)
        {
            return;
        }

        while (Count < _storedCount && now >= _nextRevealAt)
        {
            Count++;
            _headSlideStart = _nextRevealAt;
            _nextRevealAt += Spec.RevealStepSeconds;
            if (Count == _storedCount)
            {
                _releaseAt = _headSlideStart + Spec.HeadSlideSeconds + Spec.HoldSeconds;
            }
        }

        if (now >= _releaseAt)
        {
            _revealing = false;
            Release(SKColors.Transparent, now);
        }
    }

    /// <summary>
    /// Starts the fade-out. Ignored unless the trail is following a path.
    /// </summary>
    /// <param name="tint">The color to fade to, or transparent for none.</param>
    /// <param name="now">The world time.</param>
    public void Release(SKColor tint, double now)
    {
        if (Phase != TrailPhase.Active)
        {
            return;
        }

        Phase = TrailPhase.Releasing;
        ReleaseTint = tint;
        _releaseStart = now;
    }

    /// <summary>
    /// Returns the trail opacity.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The opacity in [0, 1].</returns>
    public float Opacity(double time) => Phase switch
    {
        TrailPhase.Active => 1f,
        TrailPhase.Releasing when Spec is not null => 1f - Ease.Clamp01((float)((time - _releaseStart) / Spec.FadeSeconds)),
        _ => 0f,
    };

    /// <summary>
    /// Returns how far the trail has turned to its release tint.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The tint amount in [0, 1].</returns>
    public float TintAmount(double time) =>
        Phase == TrailPhase.Releasing && ReleaseTint.Alpha > 0 ? Ease.Clamp01((float)((time - _releaseStart) / TintSeconds)) : 0f;

    /// <summary>
    /// Returns the head position, sliding from the previous point to the newest one.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The head position.</returns>
    public SKPoint Head(double time)
    {
        SKPoint last = _points[Count - 1];
        if (Count < 2 || Spec is null)
        {
            return last;
        }

        float u = Ease.OutCubic(Ease.Clamp01((float)((time - _headSlideStart) / Spec.HeadSlideSeconds)));
        SKPoint previous = _points[Count - 2];
        return new SKPoint(Ease.Lerp(previous.X, last.X, u), Ease.Lerp(previous.Y, last.Y, u));
    }

    /// <summary>
    /// Advances the fade and emits head particles at the policy-scaled rate.
    /// </summary>
    /// <param name="world">The world receiving the particles.</param>
    /// <param name="delta">The world time step.</param>
    public void Update(FxWorld world, float delta)
    {
        if (Phase == TrailPhase.Releasing && Opacity(world.Time) <= 0f)
        {
            Clear();
            return;
        }

        FxEmitterSpec? emitter = Spec?.HeadEmitter;
        if (Phase != TrailPhase.Active || emitter is null || Count == 0)
        {
            return;
        }

        _emitAccumulator += Spec!.HeadEmitRate * world.Policy.ParticleScale * delta;
        if (_emitAccumulator < 1f)
        {
            return;
        }

        SKPoint head = Head(world.Time);
        float half = Unit * HeadEmitterSize / 2f;
        var area = new SKRect(head.X - half, head.Y - half, head.X + half, head.Y + half);
        while (_emitAccumulator >= 1f)
        {
            _emitAccumulator -= 1f;
            FxEmitter.EmitOne(world, emitter, area);
        }
    }

    /// <summary>
    /// Hides the trail immediately.
    /// </summary>
    public void Clear()
    {
        Count = 0;
        _storedCount = 0;
        Phase = TrailPhase.Hidden;
        ReleaseTint = SKColors.Transparent;
        _emitAccumulator = 0f;
        _headSlideStart = double.NegativeInfinity;
        _revealing = false;
        _releaseAt = double.PositiveInfinity;
    }

    private void Store(FxTrailSpec spec, ImmutableArray<FxPoint> points, float unit)
    {
        if (_points.Length < points.Length)
        {
            Array.Resize(ref _points, Math.Max(points.Length, _points.Length * 2));
        }

        for (int i = 0; i < points.Length; i++)
        {
            _points[i] = new SKPoint(points[i].X, points[i].Y);
        }

        _storedCount = points.Length;
        Unit = Math.Max(1f, unit);
        Spec = spec;
        Phase = TrailPhase.Active;
        ReleaseTint = SKColors.Transparent;
        _revealing = false;
        _releaseAt = double.PositiveInfinity;
    }

    private bool IsPrefix(ImmutableArray<FxPoint> points)
    {
        for (int i = 0; i < Count; i++)
        {
            if (_points[i] != new SKPoint(points[i].X, points[i].Y))
            {
                return false;
            }
        }

        return true;
    }
}
