// <copyright file="SystemRandomSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Adapts a <see cref="System.Random"/> to <see cref="IRandomSource"/> so that existing callers that pass one keep
/// exactly the draws they had before: <see cref="NextInt"/> is <see cref="System.Random.Next(int)"/>.
/// </summary>
/// <remarks>
/// A seeded <see cref="System.Random"/> is not guaranteed to give the same sequence on other .NET versions, so this
/// adapter is never used for <see cref="BoardSeed"/> boards.
/// </remarks>
internal sealed class SystemRandomSource : IRandomSource
{
    private const long UInt32Range = 1L << 32;

    private readonly System.Random _random;

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemRandomSource"/> class.
    /// </summary>
    /// <param name="random">The generator to draw from.</param>
    public SystemRandomSource(System.Random random)
    {
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    /// <inheritdoc/>
    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Gameplay randomness does not require cryptographic randomness.")]
    public uint NextUInt32() => (uint)_random.NextInt64(UInt32Range);

    /// <inheritdoc/>
    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Gameplay randomness does not require cryptographic randomness.")]
    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return _random.Next(maxExclusive);
    }

    /// <inheritdoc/>
    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Gameplay randomness does not require cryptographic randomness.")]
    public double NextDouble() => _random.NextDouble();
}
