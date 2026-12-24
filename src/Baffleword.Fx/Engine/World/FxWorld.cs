// <copyright file="FxWorld.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using SkiaSharp;

/// <summary>
/// The complete, deterministic simulation state: clock, seeded generator, particles, overlays, labels, trail and
/// juice. It holds no Skia resources, so a scratch world can be simulated (for warm-up) without touching the main
/// one. The same seed and the same calls at the same steps always produce the same state. After warm-up, playing
/// effects and stepping never allocate.
/// </summary>
internal sealed class FxWorld
{
    private const int OverlayCapacity = 128;
    private const int TextCapacity = 16;
    private const int SpriteCapacity = 64;
    private const float ShakeOffsetPerUnit = 0.25f;
    private const float ScoreFontPerUnit = 0.6f;

    // A label's height above its center in font sizes, its outline and its pop's overshoot included.
    private const float ScoreHalfHeight = 0.5f;

    // The least part of its rise a label keeps under a ceiling.
    private const float ScoreLeastRise = 0.5f;
    private const float ScoreSquashKick = 3f;

    private SKRect[] _targets = new SKRect[16];

    /// <summary>
    /// Initializes a new instance of the <see cref="FxWorld"/> class.
    /// </summary>
    /// <param name="seed">The random seed.</param>
    /// <param name="particleCapacity">The particle pool capacity.</param>
    public FxWorld(uint seed, int particleCapacity)
    {
        Random = new FxRandom(seed);
        Particles = new ParticlePool(particleCapacity);
        SetPolicy(new FxRenderPolicy(FxQuality.Low, false));
    }

    /// <summary>Gets the seeded generator.</summary>
    public FxRandom Random { get; }

    /// <summary>Gets the fixed-step clock.</summary>
    public FxClock Clock { get; } = new();

    /// <summary>Gets the particles.</summary>
    public ParticlePool Particles { get; }

    /// <summary>Gets the running overlays.</summary>
    public TileOverlayPool Overlays { get; } = new(OverlayCapacity);

    /// <summary>Gets the running score labels.</summary>
    public ScoreTextPool Texts { get; } = new(TextCapacity);

    /// <summary>Gets the sprite sheets playing: one-shots over tiles and coins in flight.</summary>
    public SpritePool Sprites { get; } = new(SpriteCapacity);

    /// <summary>Gets the selection trail.</summary>
    public PathTrail Trail { get; } = new();

    /// <summary>Gets the ghost trail a hint reveals, drawn beneath the selection trail.</summary>
    public PathTrail GhostTrail { get; } = new();

    /// <summary>Gets the screen shake.</summary>
    public ScreenShake Shake { get; } = new();

    /// <summary>Gets the hit-stop.</summary>
    public HitStop HitStop { get; } = new();

    /// <summary>Gets the steady ambient emitter of a scene.</summary>
    public AmbientField Ambient { get; } = new();

    /// <summary>Gets the flash scheduler: at most three flashes in any second, none under reduced motion.</summary>
    public FlashLimiter Flashes { get; } = new();

    /// <summary>
    /// Gets or sets the colors the selection trail is drawn in (the look's), or <see langword="null"/> for its preset's.
    /// A preference, not an effect: clearing the effects keeps it.
    /// </summary>
    public FxTrailColors? TrailColors { get; set; }

    /// <summary>Gets the render policy effects are played with.</summary>
    public FxRenderPolicy Policy { get; private set; }

    /// <summary>Gets the number of flash-layer particles spawned.</summary>
    public long FlashParticlesSpawned { get; private set; }

    /// <summary>Gets the world time.</summary>
    public double Time => Clock.WorldTime;

    /// <summary>Gets the world time to extrapolate past the last step when rendering between steps.</summary>
    public float Lead => Clock.Alpha * FxClock.FixedDelta * Clock.TimeScale * HitStop.TimeScale;

    /// <summary>
    /// Gets a value indicating whether nothing is running, so the host can stop ticking. A scene's ambience keeps the
    /// world running unless reduced motion holds the scene still.
    /// </summary>
    public bool IsIdle => Particles.Count == 0 && Overlays.Count == 0 && Texts.Count == 0 && Sprites.Count == 0 && Trail.IsIdle
        && GhostTrail.IsIdle && Shake.Trauma <= 0f && !HitStop.IsActive && !(Ambient.IsActive && !Policy.ReducedMotion);

    /// <summary>
    /// Sets the render policy. Turning reduced motion on stops running shake, hit-stop, flashes and overshoot, and
    /// clears a scene's ambient particles so the scene holds still.
    /// </summary>
    /// <param name="policy">The policy.</param>
    public void SetPolicy(FxRenderPolicy policy)
    {
        Policy = policy;
        Shake.IsEnabled = policy.AllowsShake;
        HitStop.IsEnabled = policy.AllowsHitStop;
        Flashes.IsEnabled = policy.AllowsFlash;
        if (policy.ReducedMotion)
        {
            Overlays.SuppressMotion();
            Texts.SuppressMotion();
            if (Ambient.IsActive)
            {
                Particles.Clear();
            }
        }
    }

    /// <summary>
    /// Plays a preset on a set of tiles.
    /// </summary>
    /// <param name="preset">The preset.</param>
    /// <param name="tiles">The tiles in word order.</param>
    /// <param name="intensity">The intensity in [0, 1].</param>
    public void PlayOnTiles(FxEffectPreset preset, ImmutableArray<FxRect> tiles, float intensity)
    {
        if (tiles.IsDefaultOrEmpty)
        {
            return;
        }

        if (_targets.Length < tiles.Length)
        {
            Array.Resize(ref _targets, Math.Max(tiles.Length, _targets.Length * 2));
        }

        int count = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (!tiles[i].IsEmpty)
            {
                _targets[count++] = ToSkia(tiles[i]);
            }
        }

        Play(preset, count, intensity);
    }

    /// <summary>
    /// Plays a preset on one tile.
    /// </summary>
    /// <param name="preset">The preset.</param>
    /// <param name="tile">The tile.</param>
    public void PlayOnTile(FxEffectPreset preset, FxRect tile)
    {
        if (tile.IsEmpty)
        {
            return;
        }

        _targets[0] = ToSkia(tile);
        Play(preset, 1, 0f);
    }

    /// <summary>
    /// Plays a preset centered on a point.
    /// </summary>
    /// <param name="preset">The preset.</param>
    /// <param name="center">The center.</param>
    /// <param name="unit">The reference tile size.</param>
    public void PlayAtPoint(FxEffectPreset preset, FxPoint center, float unit) =>
        PlayOnTile(preset, FxRect.CenteredAt(center, Math.Max(1f, unit)));

    /// <summary>
    /// Pops a floating score label and plays the preset's particles at its origin.
    /// </summary>
    /// <param name="preset">The score preset.</param>
    /// <param name="center">The label's starting center.</param>
    /// <param name="text">The label text.</param>
    /// <param name="unit">The reference tile size.</param>
    /// <param name="ceiling">The height the label's top stays below; it starts lower when it has no room to rise.</param>
    public void PopScore(FxEffectPreset preset, FxPoint center, string text, float unit, float ceiling = float.NegativeInfinity)
    {
        float size = Math.Max(1f, unit);
        FxOverlaySpec overlay = preset.Overlay;
        float fontSize = size * ScoreFontPerUnit;
        float highest = ceiling + (fontSize * ScoreHalfHeight);
        float rise = overlay.Amplitude * size;
        float start = Math.Max(center.Y, highest + (rise * ScoreLeastRise));
        var label = new ScoreText
        {
            Text = text,
            Origin = new SKPoint(center.X, start),
            FontSize = fontSize,
            Start = Time,
            Duration = overlay.Duration,
            Rise = Math.Min(rise, start - highest),
            Fill = overlay.Color,
            Outline = overlay.AccentColor,
            Curve = Policy.AdjustEase(overlay.Curve),
            AllowsOvershoot = Policy.AllowsOvershoot,
        };

        if (label.AllowsOvershoot)
        {
            label.Squash.Kick(ScoreSquashKick);
        }

        Texts.Add(in label);
        PlayAtPoint(preset, center, size);
    }

    /// <summary>
    /// Points the trail at a new selection path; an empty path releases it.
    /// </summary>
    /// <param name="preset">The trail preset.</param>
    /// <param name="points">The path points.</param>
    /// <param name="unit">The tile unit.</param>
    public void UpdatePath(FxEffectPreset preset, ImmutableArray<FxPoint> points, float unit)
    {
        if (preset.Trail is not null)
        {
            Trail.SetPath(preset.Trail, points, unit, Time);
        }
    }

    /// <summary>
    /// Starts a ghost trail along a path: it reveals itself tile by tile (all at once under reduced motion), holds and
    /// fades on its own, leaving the selection trail untouched.
    /// </summary>
    /// <param name="preset">The ghost-trail preset.</param>
    /// <param name="points">The path points.</param>
    /// <param name="unit">The tile unit.</param>
    public void ShowGhostPath(FxEffectPreset preset, ImmutableArray<FxPoint> points, float unit)
    {
        if (preset.Trail is not null)
        {
            GhostTrail.Reveal(preset.Trail, points, unit, Time, instant: Policy.ReducedMotion);
        }
    }

    /// <summary>
    /// Advances the simulation by one fixed step.
    /// </summary>
    public void Step()
    {
        float scale = HitStop.Step(FxClock.FixedDelta);
        float delta = Clock.CompleteStep(scale);
        Shake.Update(FxClock.FixedDelta);
        double time = Clock.WorldTime;
        GhostTrail.UpdateReveal(time);
        GhostTrail.Update(this, delta);
        Trail.Update(this, delta);
        Ambient.Update(this, delta);
        Overlays.Update(time);
        Texts.Update(delta, time);
        Sprites.Update(this, time);
        Particles.Update(delta, (float)time);
    }

    /// <summary>
    /// Stops every running effect and the ambience; the clock and generator keep their state.
    /// </summary>
    public void Clear()
    {
        Ambient.Stop();
        Particles.Clear();
        Overlays.Clear();
        Texts.Clear();
        Sprites.Clear();
        Trail.Clear();
        GhostTrail.Clear();
        Shake.Reset();
        HitStop.Reset();
    }

    /// <summary>
    /// Records spawned flash-layer particles for diagnostics.
    /// </summary>
    /// <param name="count">The number spawned.</param>
    public void CountFlashParticles(int count) => FlashParticlesSpawned += count;

    private static SKRect ToSkia(FxRect rect) => new(rect.X, rect.Y, rect.Right, rect.Bottom);

    private static bool HasFlash(ImmutableArray<FxEmitterSpec> emitters)
    {
        for (int e = 0; e < emitters.Length; e++)
        {
            if (emitters[e].IsFlash)
            {
                return true;
            }
        }

        return false;
    }

    private static SKRect Bounds(ReadOnlySpan<SKRect> targets)
    {
        SKRect bounds = targets[0];
        for (int i = 1; i < targets.Length; i++)
        {
            bounds = SKRect.Union(bounds, targets[i]);
        }

        return bounds;
    }

    private void Play(FxEffectPreset preset, int count, float intensity)
    {
        if (count == 0)
        {
            return;
        }

        ReadOnlySpan<SKRect> targets = _targets.AsSpan(0, count);
        ImmutableArray<FxEmitterSpec> emitters = preset.Emitters;

        // One play is one flash, however many flash layers it has: it asks the scheduler once, and refused, it plays dark.
        bool flashes = !HasFlash(emitters) || Flashes.TryFlash(Time);
        for (int e = 0; e < emitters.Length; e++)
        {
            if (flashes || !emitters[e].IsFlash)
            {
                EmitOnTargets(emitters[e], targets, intensity);
            }
        }

        AddOverlays(preset.Overlay, targets);
        ApplyJuice(preset, intensity, FxEmitter.UnitOf(targets[^1]));
    }

    private void EmitOnTargets(FxEmitterSpec spec, ReadOnlySpan<SKRect> targets, float intensity)
    {
        switch (spec.Target)
        {
            case FxEmitterTarget.LastTile:
                FxEmitter.Emit(this, spec, targets[^1], intensity, 0);
                break;
            case FxEmitterTarget.Group:
                FxEmitter.Emit(this, spec, Bounds(targets), intensity, 0);
                break;
            default:
                for (int i = 0; i < targets.Length; i++)
                {
                    FxEmitter.Emit(this, spec, targets[i], intensity, i);
                }

                break;
        }
    }

    private void AddOverlays(FxOverlaySpec spec, ReadOnlySpan<SKRect> targets)
    {
        if (spec.Kind is FxOverlayKind.None or FxOverlayKind.ScoreText)
        {
            return;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            float unit = FxEmitter.UnitOf(targets[i]);
            var overlay = new TileOverlay
            {
                Kind = spec.Kind,
                Rect = targets[i],
                Unit = unit,
                Start = Time + (i * spec.Stagger),
                Duration = spec.Duration,
                Color = spec.Color,
                Accent = spec.AccentColor,
                FlashColor = spec.FlashColor,
                Amplitude = spec.Amplitude * unit,
                Frequency = spec.Frequency,
                Curve = Policy.AdjustEase(spec.Curve),
                AllowsFlash = Policy.AllowsFlash,
                AllowsMotion = Policy.AllowsShake,
                AllowsSweep = Policy.AllowsSweeps,
            };
            Overlays.Add(in overlay);
        }
    }

    private void ApplyJuice(FxEffectPreset preset, float intensity, float unit)
    {
        float trauma = preset.Shake + (preset.ShakePerIntensity * intensity);
        if (trauma > 0f && Policy.AllowsShake)
        {
            Shake.MaxOffset = unit * ShakeOffsetPerUnit;
            Shake.AddTrauma(trauma);
        }

        FxHitStopSpec? hitStop = preset.HitStop;
        if (hitStop is not null && intensity >= hitStop.MinIntensity && Policy.AllowsHitStop)
        {
            HitStop.Trigger(hitStop.HoldSeconds, hitStop.Scale, hitStop.RecoverSeconds);
        }
    }
}
