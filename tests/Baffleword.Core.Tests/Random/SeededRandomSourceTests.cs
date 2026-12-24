// <copyright file="SeededRandomSourceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Tests for <see cref="SeededRandomSource"/> seeding and streams. The published reference vectors are in
/// <see cref="PcgReferenceVectorTests"/>.
/// </summary>
public sealed class SeededRandomSourceTests
{
    // PCG_DEFAULT_INCREMENT_64 (1442695040888963407) is (stream << 1) | 1 for this stream.
    private const ulong DefaultStream = 1442695040888963407UL >> 1;

    [Fact]
    public void FromSeed_SameSeed_GivesTheSameSequence()
    {
        Take(SeededRandomSource.FromSeed(123_456_789), 64)
            .Should().Equal(Take(SeededRandomSource.FromSeed(123_456_789), 64));
    }

    [Fact]
    public void FromSeed_DifferentSeeds_GiveDifferentSequences()
    {
        Take(SeededRandomSource.FromSeed(1), 8).Should().NotEqual(Take(SeededRandomSource.FromSeed(2), 8));
    }

    [Fact]
    public void FromSeedAndStream_DifferentStreams_GiveDifferentSequences()
    {
        Take(SeededRandomSource.FromSeedAndStream(42, 54), 8)
            .Should().NotEqual(Take(SeededRandomSource.FromSeedAndStream(42, 55), 8));
    }

    [Theory]
    [InlineData(0UL)]
    [InlineData(42UL)]
    [InlineData(ulong.MaxValue)]
    public void FromSeed_IsTheDefaultStream(ulong seed)
    {
        Take(SeededRandomSource.FromSeed(seed), 16)
            .Should().Equal(Take(SeededRandomSource.FromSeedAndStream(seed, DefaultStream), 16));
    }

    [Fact]
    public void FromSeedAndStream_IgnoresTheTopBitOfTheStream()
    {
        Take(SeededRandomSource.FromSeedAndStream(9, 54), 8)
            .Should().Equal(Take(SeededRandomSource.FromSeedAndStream(9, 54UL | (1UL << 63)), 8));
    }

    [Fact]
    public void FromSeed_Zero_ProducesAVariedSequence()
    {
        Take(SeededRandomSource.FromSeed(0), 64).Distinct().Should().HaveCount(64);
    }

    [Fact]
    public void NextDouble_Seed42Stream54_MatchesValuesDerivedFromTheReferenceOutputs()
    {
        // From the published outputs 0xa15c02b7 0x7b47f409, 0xba1d3330 0x83d2f293 and 0xbfa4784b 0xcbed606e:
        // ((high << 32 | low) >> 11) * 2^-53, evaluated exactly.
        SeededRandomSource source = SeededRandomSource.FromSeedAndStream(42, 54);

        double[] values = [source.NextDouble(), source.NextDouble(), source.NextDouble()];

        values.Should().Equal(0.6303102205231708, 0.7270080560154601, 0.7486033616113921);
    }

    private static uint[] Take(SeededRandomSource source, int count) =>
        Enumerable.Range(0, count).Select(_ => source.NextUInt32()).ToArray();
}
