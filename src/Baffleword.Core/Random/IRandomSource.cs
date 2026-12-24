// <copyright file="IRandomSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

/// <summary>
/// A source of random numbers for gameplay. Not for security use.
/// </summary>
/// <remarks>
/// Use <see cref="SeededRandomSource"/> when a seed must reproduce the same draws on every OS, architecture and
/// .NET version, and <see cref="RandomSource.CreateUnseeded"/> for fresh entropy. Implementations are not required to
/// be thread-safe.
/// </remarks>
public interface IRandomSource
{
    /// <summary>
    /// Returns the next 32 random bits.
    /// </summary>
    /// <returns>A value uniformly distributed over the whole <see cref="uint"/> range.</returns>
    uint NextUInt32();

    /// <summary>
    /// Returns a uniformly distributed integer in [0, <paramref name="maxExclusive"/>), without modulo bias.
    /// </summary>
    /// <param name="maxExclusive">The exclusive upper bound; must be positive.</param>
    /// <returns>An integer from 0 to <paramref name="maxExclusive"/> - 1.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxExclusive"/> is zero or negative.</exception>
    int NextInt(int maxExclusive);

    /// <summary>
    /// Returns a uniformly distributed value in [0, 1).
    /// </summary>
    /// <returns>A value that is at least 0 and less than 1.</returns>
    double NextDouble();
}
