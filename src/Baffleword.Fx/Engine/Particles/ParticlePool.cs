// <copyright file="ParticlePool.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Fixed-capacity particle storage. Spawning and updating never allocate: dead particles are swap-removed and a
/// full pool recycles a live slot instead of growing.
/// </summary>
internal sealed class ParticlePool
{
    /// <summary>The largest capacity the 16-bit vertex indices of the batch renderer can address.</summary>
    public const int MaxCapacity = 16383;

    // The widest sprites in the atlas: the streak is four times as wide as it is tall, every other sprite at most twice.
    private const float StreakAspect = 4f;
    private const float WidestSpriteAspect = 2f;

    private readonly Particle[] _items;
    private int _recycleCursor;

    /// <summary>
    /// Initializes a new instance of the <see cref="ParticlePool"/> class.
    /// </summary>
    /// <param name="capacity">The fixed number of slots, at most <see cref="MaxCapacity"/>.</param>
    public ParticlePool(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaxCapacity);
        _items = new Particle[capacity];
    }

    /// <summary>Gets the number of live particles, including ones waiting out a spawn delay.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the fixed number of slots.</summary>
    public int Capacity => _items.Length;

    /// <summary>Gets the number of particles spawned since creation.</summary>
    public long TotalSpawned { get; private set; }

    /// <summary>Gets the number of live particles overwritten because the pool was full.</summary>
    public long TotalRecycled { get; private set; }

    /// <summary>Gets the live particles.</summary>
    public Span<Particle> Alive => _items.AsSpan(0, Count);

    /// <summary>
    /// Returns a cleared slot for a new particle, recycling a live one when the pool is full.
    /// </summary>
    /// <returns>A reference to the slot.</returns>
    public ref Particle Spawn()
    {
        TotalSpawned++;
        if (Count < _items.Length)
        {
            ref Particle fresh = ref _items[Count++];
            fresh = default;
            return ref fresh;
        }

        TotalRecycled++;
        _recycleCursor = (_recycleCursor + 1) % _items.Length;
        ref Particle reused = ref _items[_recycleCursor];
        reused = default;
        return ref reused;
    }

    /// <summary>
    /// Gets a box that holds every drawn particle: its largest size, stretched along its speed for a streak, widened for
    /// the widest sprite, plus the step the renderer extrapolates ahead. Particles waiting out a spawn delay are not
    /// drawn and are left out.
    /// </summary>
    /// <param name="bounds">The box, in world coordinates.</param>
    /// <returns><see langword="true"/> when at least one particle is drawn.</returns>
    public bool TryGetBounds(out FxRect bounds)
    {
        float left = float.MaxValue;
        float top = float.MaxValue;
        float right = float.MinValue;
        float bottom = float.MinValue;
        foreach (ref readonly Particle p in Alive)
        {
            if (p.Age < 0f)
            {
                continue;
            }

            FxRect box = BoundsOf(in p);
            left = MathF.Min(left, box.X);
            top = MathF.Min(top, box.Y);
            right = MathF.Max(right, box.Right);
            bottom = MathF.Max(bottom, box.Bottom);
        }

        bounds = right >= left ? new FxRect(left, top, right - left, bottom - top) : default;
        return right >= left;
    }

    /// <summary>
    /// Copies the box of every drawn particle (see <see cref="TryGetBounds"/>), one per particle.
    /// </summary>
    /// <param name="destination">Receives the boxes.</param>
    /// <param name="count">The number of boxes copied.</param>
    /// <returns><see langword="false"/> when more particles are drawn than <paramref name="destination"/> holds.</returns>
    public bool TryCopyBounds(Span<FxRect> destination, out int count)
    {
        count = 0;
        foreach (ref readonly Particle p in Alive)
        {
            if (p.Age < 0f)
            {
                continue;
            }

            if (count == destination.Length)
            {
                return false;
            }

            destination[count++] = BoundsOf(in p);
        }

        return true;
    }

    /// <summary>
    /// Removes every particle.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_items, 0, Count);
        Count = 0;
    }

    /// <summary>
    /// Advances every particle by one step and removes the dead ones.
    /// </summary>
    /// <param name="delta">The world time step in seconds.</param>
    /// <param name="time">The world time, used for turbulence.</param>
    public void Update(float delta, float time)
    {
        if (delta <= 0f)
        {
            return;
        }

        Particle[] items = _items;
        int i = 0;
        while (i < Count)
        {
            ref Particle p = ref items[i];
            p.Age += delta;
            if (p.Age >= p.Life)
            {
                Count--;
                items[i] = items[Count];
                items[Count] = default;
                continue;
            }

            if (p.Age >= 0f)
            {
                Integrate(ref p, delta, time);
            }

            i++;
        }
    }

    private static FxRect BoundsOf(in Particle p)
    {
        float speed = MathF.Sqrt((p.VelocityX * p.VelocityX) + (p.VelocityY * p.VelocityY));
        float half = MathF.Max(MathF.Abs(p.StartSize), MathF.Abs(p.EndSize)) * 0.5f;
        float reach = p.Shape == ParticleShape.Streak
            ? half * StreakAspect * (1f + (speed * MathF.Abs(p.Stretch)))
            : half * WidestSpriteAspect;
        reach += speed * FxClock.FixedDelta;
        return new FxRect(p.X - reach, p.Y - reach, 2f * reach, 2f * reach);
    }

    private static void Integrate(ref Particle p, float delta, float time)
    {
        if (p.Drag > 0f)
        {
            float damping = 1f / (1f + (p.Drag * delta));
            p.VelocityX *= damping;
            p.VelocityY *= damping;
        }

        p.VelocityY += p.Gravity * delta;
        if (p.Turbulence > 0f)
        {
            // Cheap curl-like drift so light particles wander instead of flying straight.
            p.VelocityX += MathF.Sin((p.Y * 0.031f) + (time * 1.7f) + p.Seed) * p.Turbulence * delta;
            p.VelocityY += MathF.Cos((p.X * 0.027f) + (time * 1.3f) + (p.Seed * 1.3f)) * p.Turbulence * delta * 0.6f;
        }

        p.X += p.VelocityX * delta;
        p.Y += p.VelocityY * delta;
        p.Rotation += p.RotationSpeed * delta;
        p.Flip += p.FlipSpeed * delta;
    }
}
