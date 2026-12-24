// <copyright file="AmbientField.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using SkiaSharp;

/// <summary>
/// The steady emitter of a scene's ambient particles: one layer for a preset, or several for a look's sheet (petals
/// falling, butterflies fluttering, pollen floating). Each layer emits at its rate for its region's area, thinned by
/// the quality tier, and none emits under reduced motion (a still scene). Allocation-free once started.
/// </summary>
internal sealed class AmbientField
{
    private const float SquarePixelsPerMegapixel = 1_000_000f;

    private SKRect[] _spawns = [];
    private float[] _megapixels = [];
    private float[] _accumulators = [];

    /// <summary>Gets the running layers; empty for none.</summary>
    public ImmutableArray<FxAmbientSpec> Layers { get; private set; } = [];

    /// <summary>Gets the first running layer, or <see langword="null"/> for none.</summary>
    public FxAmbientSpec? Spec => Layers.IsDefaultOrEmpty ? null : Layers[0];

    /// <summary>Gets the scene area the ambience covers.</summary>
    public FxRect Area { get; private set; }

    /// <summary>Gets a value indicating whether an ambience is set on a non-empty scene.</summary>
    public bool IsActive => !Layers.IsDefaultOrEmpty && !Area.IsEmpty;

    /// <summary>
    /// Sets a single-layer ambience and the scene area it covers.
    /// </summary>
    /// <param name="spec">The ambience.</param>
    /// <param name="area">The scene area in device-independent pixels.</param>
    public void Start(FxAmbientSpec spec, FxRect area)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Start([spec], area);
    }

    /// <summary>
    /// Sets the ambient layers and the scene area they cover. The same layers again only resize.
    /// </summary>
    /// <param name="layers">The layers; at least one.</param>
    /// <param name="area">The scene area in device-independent pixels.</param>
    public void Start(ImmutableArray<FxAmbientSpec> layers, FxRect area)
    {
        if (layers.IsDefaultOrEmpty)
        {
            throw new ArgumentException("An ambience has at least one layer.", nameof(layers));
        }

        if (!IsSame(layers))
        {
            _spawns = new SKRect[layers.Length];
            _megapixels = new float[layers.Length];
            _accumulators = new float[layers.Length];
        }

        Layers = layers;
        Area = area;
        for (int i = 0; i < layers.Length; i++)
        {
            FxRect region = layers[i].Region;
            _spawns[i] = SKRect.Create(
                area.X + (region.X * area.Width),
                area.Y + (region.Y * area.Height),
                Math.Max(1f, region.Width * area.Width),
                Math.Max(1f, region.Height * area.Height));
            _megapixels[i] = _spawns[i].Width * _spawns[i].Height / SquarePixelsPerMegapixel;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the given layers are the running ones (the same specs, in the same order).
    /// </summary>
    /// <param name="layers">The layers.</param>
    /// <returns><see langword="true"/> when they are the running layers.</returns>
    public bool IsSame(ImmutableArray<FxAmbientSpec> layers)
    {
        if (Layers.IsDefaultOrEmpty || layers.IsDefaultOrEmpty || Layers.Length != layers.Length)
        {
            return false;
        }

        for (int i = 0; i < layers.Length; i++)
        {
            if (!ReferenceEquals(Layers[i], layers[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Stops emitting; particles already alive live out their lives.
    /// </summary>
    public void Stop()
    {
        Layers = [];
        Array.Clear(_accumulators);
    }

    /// <summary>
    /// Emits the particles due this step.
    /// </summary>
    /// <param name="world">The world receiving the particles.</param>
    /// <param name="delta">The world time step in seconds.</param>
    public void Update(FxWorld world, float delta)
    {
        if (Layers.IsDefaultOrEmpty || Area.IsEmpty || world.Policy.ReducedMotion)
        {
            return;
        }

        for (int i = 0; i < Layers.Length; i++)
        {
            FxAmbientSpec spec = Layers[i];
            _accumulators[i] += spec.RatePerMegapixel * _megapixels[i] * world.Policy.ParticleScale * delta;
            while (_accumulators[i] >= 1f)
            {
                _accumulators[i] -= 1f;
                FxEmitter.EmitOne(world, spec.Particles, _spawns[i]);
            }
        }
    }
}
