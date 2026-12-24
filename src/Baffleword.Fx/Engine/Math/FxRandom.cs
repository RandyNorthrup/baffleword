// <copyright file="FxRandom.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Seeded xorshift32 generator. The same seed always yields the same sequence on every platform, so effect captures
/// are reproducible; it never allocates. Not for security use.
/// </summary>
public sealed class FxRandom
{
    private const uint ZeroSeedReplacement = 0x9E3779B9u;
    private const float UnitScale = 1f / 16777216f;

    private uint _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="FxRandom"/> class.
    /// </summary>
    /// <param name="seed">The seed; zero is replaced by a fixed non-zero constant.</param>
    public FxRandom(uint seed)
    {
        _state = Normalize(seed);
    }

    /// <summary>Gets the internal state, which identifies the position in the sequence.</summary>
    public uint State => _state;

    /// <summary>
    /// Restarts the sequence from a seed.
    /// </summary>
    /// <param name="seed">The seed; zero is replaced by a fixed non-zero constant.</param>
    public void Reseed(uint seed) => _state = Normalize(seed);

    /// <summary>
    /// Returns the next 32 random bits.
    /// </summary>
    /// <returns>A uniformly distributed value.</returns>
    public uint NextBits()
    {
        uint x = _state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _state = x;
        return x;
    }

    /// <summary>
    /// Returns a value in [0, 1).
    /// </summary>
    /// <returns>A uniformly distributed value.</returns>
    public float NextUnit() => (NextBits() >> 8) * UnitScale;

    /// <summary>
    /// Returns a value in [min, max).
    /// </summary>
    /// <param name="min">The inclusive lower bound.</param>
    /// <param name="max">The exclusive upper bound.</param>
    /// <returns>A uniformly distributed value.</returns>
    public float Range(float min, float max) => min + ((max - min) * NextUnit());

    /// <summary>
    /// Returns a value in [-1, 1).
    /// </summary>
    /// <returns>A uniformly distributed value.</returns>
    public float Symmetric() => (NextUnit() * 2f) - 1f;

    /// <summary>
    /// Returns an index in [0, count).
    /// </summary>
    /// <param name="count">The number of choices; must be positive.</param>
    /// <returns>A uniformly distributed index.</returns>
    public int NextIndex(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return (int)(NextBits() % (uint)count);
    }

    /// <summary>
    /// Returns <see langword="true"/> with the given probability.
    /// </summary>
    /// <param name="probability">The probability in [0, 1].</param>
    /// <returns>The outcome.</returns>
    public bool Chance(float probability) => NextUnit() < probability;

    /// <summary>
    /// Returns an angle in radians in [0, 2π).
    /// </summary>
    /// <returns>A uniformly distributed angle.</returns>
    public float Angle() => NextUnit() * MathF.Tau;

    private static uint Normalize(uint seed) => seed == 0 ? ZeroSeedReplacement : seed;
}
