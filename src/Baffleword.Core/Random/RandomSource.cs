// <copyright file="RandomSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

using System.Buffers.Binary;
using System.Security.Cryptography;

/// <summary>
/// Base class for random sources: a subclass supplies 32 random bits per call, and this class derives bounded
/// integers and doubles from them with fixed, platform-independent integer arithmetic.
/// </summary>
public abstract class RandomSource : IRandomSource
{
    private const int EntropyBytes = 2 * sizeof(ulong);
    private const int WordBits = 32;
    private const int DoubleMantissaBits = 53;
    private const int DoubleShift = 64 - DoubleMantissaBits;

    // 2^-53, written as an exact constant so the scaling is a single exact multiply.
    private const double DoubleUnit = 1.0 / 9007199254740992.0;

    /// <summary>
    /// Creates a source seeded with fresh entropy from <see cref="RandomNumberGenerator"/>, for unseeded play.
    /// </summary>
    /// <returns>A PCG32 source with a random 64-bit seed and a random stream.</returns>
    public static IRandomSource CreateUnseeded()
    {
        Span<byte> entropy = stackalloc byte[EntropyBytes];
        RandomNumberGenerator.Fill(entropy);
        ulong seed = BinaryPrimitives.ReadUInt64LittleEndian(entropy);
        ulong stream = BinaryPrimitives.ReadUInt64LittleEndian(entropy[sizeof(ulong)..]);
        return SeededRandomSource.FromSeedAndStream(seed, stream);
    }

    /// <inheritdoc/>
    public abstract uint NextUInt32();

    /// <inheritdoc/>
    /// <remarks>
    /// Uses the rejection method of the PCG reference <c>pcg32_boundedrand_r</c>: a draw below
    /// 2^32 mod <paramref name="maxExclusive"/> is discarded and drawn again, so every result is backed by exactly
    /// floor(2^32 / <paramref name="maxExclusive"/>) raw values. The accepted draw is reduced with a 32-bit modulo.
    /// A power-of-two bound never rejects, and for any <see cref="int"/> bound a draw is rejected with probability
    /// below one third, so the loop ends quickly.
    /// </remarks>
    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);

        uint bound = (uint)maxExclusive;
        uint threshold = unchecked(0u - bound) % bound;
        uint draw;
        do
        {
            draw = NextUInt32();
        }
        while (draw < threshold);

        return (int)(draw % bound);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Takes two draws, the first as the high word, keeps the top 53 bits and scales them by 2^-53. Both steps are
    /// exact in IEEE 754 double precision, so the result is bit-identical on every platform.
    /// </remarks>
    public double NextDouble()
    {
        ulong high = NextUInt32();
        ulong low = NextUInt32();
        ulong mantissa = ((high << WordBits) | low) >> DoubleShift;
        return mantissa * DoubleUnit;
    }
}
