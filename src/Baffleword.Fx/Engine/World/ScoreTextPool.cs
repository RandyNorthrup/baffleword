// <copyright file="ScoreTextPool.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Fixed-capacity storage for running score labels; adding and expiring never allocate.
/// </summary>
internal sealed class ScoreTextPool
{
    private readonly ScoreText[] _items;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScoreTextPool"/> class.
    /// </summary>
    /// <param name="capacity">The fixed number of slots.</param>
    public ScoreTextPool(int capacity)
    {
        _items = new ScoreText[capacity];
    }

    /// <summary>Gets the number of running labels.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the running labels.</summary>
    public ReadOnlySpan<ScoreText> Active => _items.AsSpan(0, Count);

    /// <summary>
    /// Starts a label; when full, the oldest label is replaced.
    /// </summary>
    /// <param name="text">The label.</param>
    public void Add(in ScoreText text)
    {
        if (Count < _items.Length)
        {
            _items[Count++] = text;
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

        _items[oldest] = text;
    }

    /// <summary>
    /// Advances the squash springs and removes finished labels.
    /// </summary>
    /// <param name="delta">The world time step.</param>
    /// <param name="time">The world time.</param>
    public void Update(float delta, double time)
    {
        int i = 0;
        while (i < Count)
        {
            ref ScoreText text = ref _items[i];
            if (time >= text.Start + text.Duration)
            {
                Count--;
                _items[i] = _items[Count];
                _items[Count] = default;
                continue;
            }

            if (time >= text.Start)
            {
                text.Squash.Step(delta);
            }

            i++;
        }
    }

    /// <summary>
    /// Stops overshoot, squash and stretch of running labels (reduced motion turned on).
    /// </summary>
    public void SuppressMotion()
    {
        for (int i = 0; i < Count; i++)
        {
            ref ScoreText text = ref _items[i];
            text.AllowsOvershoot = false;
            text.Curve = Ease.WithoutOvershoot(text.Curve);
            text.Squash.Reset();
        }
    }

    /// <summary>
    /// Removes every label.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_items, 0, Count);
        Count = 0;
    }
}
