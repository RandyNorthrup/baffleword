// <copyright file="SeededRandomSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

using System.Numerics;

/// <summary>
/// PCG32 (PCG-XSH-RR 64/32, M. E. O'Neill, 2014). A seed always produces the same sequence on every OS,
/// architecture and .NET version. Not thread-safe and not for security use.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why PCG32.</b> The algorithm is defined entirely by 64-bit unsigned multiply, add, shift and rotate, all
/// wrapping modulo 2^64 or 2^32. That arithmetic is exact in C# on every platform: no floating point, no byte-order
/// conversion and no runtime-version dependence. <see cref="System.Random"/> makes no such promise for a seeded
/// instance. The reference implementation also turns one 64-bit seed into the full state (<c>pcg32_srandom_r</c>),
/// so no second algorithm has to be pinned. SplitMix64 feeding xoshiro256** would need both algorithms and 256 bits
/// of state. Finally, the reference test suite publishes expected outputs both for the raw generator and for its
/// rejection-sampled bounded draws and a Fisher-Yates deal, which are exactly the operations that board generation
/// uses. The tests check this port against those published values. The statistical quality (TestU01 BigCrush clean,
/// period 2^64 per stream, 2^63 streams) is far beyond what dice need.
/// </para>
/// <para>
/// <b>Algorithm.</b> state = state * 6364136223846793005 + increment (mod 2^64), where the increment is
/// (stream &lt;&lt; 1) | 1. Each output is the old state's XSH-RR permutation: ((state &gt;&gt; 18) ^ state) &gt;&gt; 27,
/// truncated to 32 bits and rotated right by state &gt;&gt; 59. Seeding starts from state 0, steps once, adds the seed
/// and steps again. <see cref="FromSeed"/> uses the library's default increment 1442695040888963407, so it equals
/// the reference <c>pcg32s_srandom_r(seed)</c>.
/// </para>
/// </remarks>
public sealed class SeededRandomSource : RandomSource
{
    private const ulong Multiplier = 6364136223846793005UL;
    private const ulong DefaultIncrement = 1442695040888963407UL;
    private const int XorShift = 18;
    private const int OutputShift = 27;
    private const int RotationShift = 59;

    private readonly ulong _increment;
    private ulong _state;

    private SeededRandomSource(ulong seed, ulong increment)
    {
        _increment = increment;
        _state = 0UL;
        Step();
        _state = unchecked(_state + seed);
        Step();
    }

    /// <summary>
    /// Creates a source for a seed on PCG's default stream (<c>pcg32s_srandom_r(seed)</c> in the reference library).
    /// </summary>
    /// <param name="seed">The seed. Every value, including zero, is valid.</param>
    /// <returns>A new source positioned at the start of the seed's sequence.</returns>
    public static SeededRandomSource FromSeed(ulong seed) => new(seed, DefaultIncrement);

    /// <summary>
    /// Creates a source for a seed on a chosen stream (<c>pcg32_srandom_r(seed, stream)</c> in the reference
    /// library). Different streams never share a sequence. The top bit of <paramref name="stream"/> is ignored.
    /// </summary>
    /// <param name="seed">The seed (the reference's <c>initstate</c>).</param>
    /// <param name="stream">The stream selector (the reference's <c>initseq</c>).</param>
    /// <returns>A new source positioned at the start of the sequence.</returns>
    public static SeededRandomSource FromSeedAndStream(ulong seed, ulong stream) =>
        new(seed, (stream << 1) | 1UL);

    /// <inheritdoc/>
    public override uint NextUInt32()
    {
        ulong previous = _state;
        Step();
        uint xorShifted = (uint)(((previous >> XorShift) ^ previous) >> OutputShift);
        int rotation = (int)(previous >> RotationShift);
        return BitOperations.RotateRight(xorShifted, rotation);
    }

    private void Step() => _state = unchecked((_state * Multiplier) + _increment);
}
