// <copyright file="RandomSourceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Tests for the bounded-integer and double algorithms that <see cref="RandomSource"/> builds on raw draws.
/// </summary>
public sealed class RandomSourceTests
{
    // 3 * 2^29. 2^32 = 2 * bound + 2^30, so the rejection threshold (2^32 mod bound) is 2^30.
    // Plain modulo would give results below 2^30 three raw values each and the rest two, which puts
    // 9/16 of all draws (not 1/2) below bound / 2.
    private const int SkewedBound = 3 << 29;
    private const uint SkewedThreshold = 1u << 30;
    private const double DoubleUnit = 1.0 / 9007199254740992.0;

    [Fact]
    public void NextInt_DiscardsDrawsBelowTheThreshold()
    {
        var source = new ScriptedRandomSource(0u, SkewedThreshold - 1, SkewedThreshold + 5);

        int result = source.NextInt(SkewedBound);

        result.Should().Be((int)SkewedThreshold + 5, "the first two draws fall below 2^32 mod bound and are rejected");
        source.DrawCount.Should().Be(3);
    }

    [Fact]
    public void NextInt_AcceptsADrawEqualToTheThreshold()
    {
        var source = new ScriptedRandomSource(SkewedThreshold);

        source.NextInt(SkewedBound).Should().Be((int)SkewedThreshold);
        source.DrawCount.Should().Be(1);
    }

    [Fact]
    public void NextInt_ReducesTheAcceptedDrawModuloTheBound()
    {
        var source = new ScriptedRandomSource(uint.MaxValue);

        // 4294967295 mod 1610612736 = 1073741823
        source.NextInt(SkewedBound).Should().Be(1_073_741_823);
    }

    [Fact]
    public void NextInt_OfOne_AlwaysReturnsZeroAndTakesOneDraw()
    {
        var scripted = new ScriptedRandomSource(0u, uint.MaxValue, 12345u);
        for (int i = 0; i < 3; i++)
        {
            scripted.NextInt(1).Should().Be(0);
        }

        scripted.DrawCount.Should().Be(3);

        SeededRandomSource seeded = SeededRandomSource.FromSeed(7);
        Enumerable.Range(0, 1_000).Select(_ => seeded.NextInt(1)).Should().OnlyContain(value => value == 0);
    }

    [Theory]
    [InlineData(0u, 0)]
    [InlineData(uint.MaxValue, 7)]
    [InlineData(13u, 5)]
    public void NextInt_PowerOfTwoBound_NeverRejects(uint draw, int expected)
    {
        var source = new ScriptedRandomSource(draw);

        source.NextInt(8).Should().Be(expected);
        source.DrawCount.Should().Be(1, "2^32 mod 8 is 0, so nothing is rejected");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NextInt_NonPositiveBound_ThrowsArgumentOutOfRangeException(int bound)
    {
        var source = new ScriptedRandomSource(1u);

        Action act = () => source.NextInt(bound);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxExclusive");
        source.DrawCount.Should().Be(0);
    }

    [Fact]
    public void NextInt_LargestBound_StaysInRange()
    {
        SeededRandomSource source = SeededRandomSource.FromSeed(11);

        Enumerable.Range(0, 10_000).Select(_ => source.NextInt(int.MaxValue))
            .Should().OnlyContain(value => value >= 0 && value < int.MaxValue);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(10)]
    public void NextInt_SmallNonPowerOfTwoBound_IsUniformWithinTolerance(int bound)
    {
        const int DrawsPerValue = 20_000;
        SeededRandomSource source = SeededRandomSource.FromSeed(2026);
        int draws = bound * DrawsPerValue;
        int[] counts = new int[bound];

        for (int i = 0; i < draws; i++)
        {
            counts[source.NextInt(bound)]++;
        }

        // Each count is binomial(draws, 1 / bound); five standard deviations leaves no room for a fluke.
        double sigma = Math.Sqrt(DrawsPerValue * (1.0 - (1.0 / bound)));
        counts.Should().OnlyContain(
            count => Math.Abs(count - DrawsPerValue) <= 5 * sigma,
            "every value in [0, {0}) should come up about {1} times",
            bound,
            DrawsPerValue);
    }

    [Fact]
    public void NextInt_LargeNonPowerOfTwoBound_IsUnbiased()
    {
        const int Draws = 200_000;
        SeededRandomSource source = SeededRandomSource.FromSeed(2026);
        int belowHalf = 0;

        for (int i = 0; i < Draws; i++)
        {
            if (source.NextInt(SkewedBound) < SkewedBound / 2)
            {
                belowHalf++;
            }
        }

        // Unbiased: 0.5 with a standard deviation of 0.0011, so 0.005 is about 4.5 sigma.
        // Modulo reduction would give 0.5625.
        double fraction = belowHalf / (double)Draws;
        fraction.Should().BeApproximately(0.5, 0.005, "rejection sampling keeps NextInt({0}) uniform", SkewedBound);
    }

    [Theory]
    [InlineData(0u, 0u, 0.0)]
    [InlineData(0x8000_0000u, 0u, 0.5)]
    [InlineData(1u, 0u, 1.0 / 4294967296.0)]
    [InlineData(0u, 0x800u, DoubleUnit)]
    [InlineData(0u, 0x7FFu, 0.0)]
    [InlineData(uint.MaxValue, uint.MaxValue, 1.0 - DoubleUnit)]
    public void NextDouble_ScalesTheTop53BitsOfHighThenLowDraw(uint high, uint low, double expected)
    {
        var source = new ScriptedRandomSource(high, low);

        source.NextDouble().Should().Be(expected);
        source.DrawCount.Should().Be(2);
    }

    [Fact]
    public void NextDouble_StaysBelowOneAndAveragesOneHalf()
    {
        const int Draws = 100_000;
        SeededRandomSource source = SeededRandomSource.FromSeed(99);
        double[] values = Enumerable.Range(0, Draws).Select(_ => source.NextDouble()).ToArray();

        values.Should().OnlyContain(value => value >= 0.0 && value < 1.0);

        // The mean of uniform [0, 1) draws has a standard deviation of 0.00091 at this sample size.
        values.Average().Should().BeApproximately(0.5, 0.005);
    }

    [Fact]
    public void CreateUnseeded_ProducesIndependentSequences()
    {
        IRandomSource first = RandomSource.CreateUnseeded();
        IRandomSource second = RandomSource.CreateUnseeded();

        uint[] firstDraws = [first.NextUInt32(), first.NextUInt32(), first.NextUInt32(), first.NextUInt32()];
        uint[] secondDraws = [second.NextUInt32(), second.NextUInt32(), second.NextUInt32(), second.NextUInt32()];

        firstDraws.Should().NotEqual(secondDraws, "each unseeded source takes 128 bits of fresh entropy");
    }
}
