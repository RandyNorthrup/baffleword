// <copyright file="TileOverlayPool.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Fixed-capacity storage for running overlays; adding and expiring never allocate.
/// </summary>
internal sealed class TileOverlayPool
{
    private readonly TileOverlay[] _items;

    /// <summary>
    /// Initializes a new instance of the <see cref="TileOverlayPool"/> class.
    /// </summary>
    /// <param name="capacity">The fixed number of slots.</param>
    public TileOverlayPool(int capacity)
    {
        _items = new TileOverlay[capacity];
    }

    /// <summary>Gets the number of running overlays.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the running overlays.</summary>
    public ReadOnlySpan<TileOverlay> Active => _items.AsSpan(0, Count);

    /// <summary>
    /// Starts an overlay; when full, the oldest overlay is replaced.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    public void Add(in TileOverlay overlay)
    {
        if (Count < _items.Length)
        {
            _items[Count++] = overlay;
            return;
        }

        int oldest = 0;
        for (int i = 1; i < Count; i++)
        {
            if (_items[i].Start < _items[oldest].Start)
            {
                oldest = i;
            }
        }

        _items[oldest] = overlay;
    }

    /// <summary>
    /// Removes the overlays that have finished.
    /// </summary>
    /// <param name="time">The world time.</param>
    public void Update(double time)
    {
        int i = 0;
        while (i < Count)
        {
            if (time >= _items[i].Start + _items[i].Duration)
            {
                Count--;
                _items[i] = _items[Count];
                _items[Count] = default;
            }
            else
            {
                i++;
            }
        }
    }

    /// <summary>
    /// Stops all flashes, wiggles and sweeps of running overlays (reduced motion turned on).
    /// </summary>
    public void SuppressMotion()
    {
        for (int i = 0; i < Count; i++)
        {
            ref TileOverlay overlay = ref _items[i];
            overlay.AllowsFlash = false;
            overlay.AllowsMotion = false;
            overlay.AllowsSweep = false;
            overlay.Curve = Ease.WithoutOvershoot(overlay.Curve);
        }
    }

    /// <summary>
    /// Returns the strongest flash opacity of all running overlays.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The opacity in [0, 1].</returns>
    public float MaxFlashAlpha(double time)
    {
        float max = 0f;
        for (int i = 0; i < Count; i++)
        {
            max = Math.Max(max, OverlayCurves.FlashAlpha(in _items[i], time));
        }

        return max;
    }

    /// <summary>
    /// Returns the strongest hint glow of all running overlays.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The glow strength in [0, 1].</returns>
    public float MaxHintGlow(double time)
    {
        float max = 0f;
        for (int i = 0; i < Count; i++)
        {
            max = Math.Max(max, OverlayCurves.HintGlowStrength(in _items[i], time));
        }

        return max;
    }

    /// <summary>
    /// Returns the largest head-shake offset of all running overlays.
    /// </summary>
    /// <param name="time">The world time.</param>
    /// <returns>The absolute offset in device-independent pixels.</returns>
    public float MaxWiggle(double time)
    {
        float max = 0f;
        for (int i = 0; i < Count; i++)
        {
            max = Math.Max(max, MathF.Abs(OverlayCurves.WiggleOffset(in _items[i], time)));
        }

        return max;
    }

    /// <summary>
    /// Removes every overlay.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_items, 0, Count);
        Count = 0;
    }
}
