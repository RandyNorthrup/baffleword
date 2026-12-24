// <copyright file="RandomSourceExtensionsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Tests for <see cref="RandomSourceExtensions"/>. The reference card deal is checked in
/// <see cref="PcgReferenceVectorTests"/>.
/// </summary>
public sealed class RandomSourceExtensionsTests
{
    [Fact]
    public void Shuffle_NullSource_ThrowsArgumentNullException()
    {
        int[] items = [1, 2, 3];

        Action act = () => RandomSourceExtensions.Shuffle(null!, items.AsSpan());

        act.Should().Throw<ArgumentNullException>().WithParameterName("random");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Shuffle_FewerThanTwoItems_TakesNoDraws(int length)
    {
        var source = new ScriptedRandomSource();
        int[] items = Enumerable.Range(0, length).ToArray();

        source.Shuffle(items.AsSpan());

        source.DrawCount.Should().Be(0);
        items.Should().Equal(Enumerable.Range(0, length));
    }

    [Fact]
    public void Shuffle_DrawsFromTheLastIndexDown()
    {
        // NextInt(4), NextInt(3), NextInt(2) all return 0 (raw 3 is used for NextInt(3) because its rejection
        // threshold, 2^32 mod 3, is 1): swap 3<->0, then 2<->0, then 1<->0.
        var source = new ScriptedRandomSource(0u, 3u, 0u);
        char[] items = ['a', 'b', 'c', 'd'];

        source.Shuffle(items.AsSpan());

        new string(items).Should().Be("bcda");
        source.DrawCount.Should().Be(3);
    }

    [Fact]
    public void Shuffle_KeepsEveryItem()
    {
        SeededRandomSource source = SeededRandomSource.FromSeed(5);
        int[] items = Enumerable.Range(0, 100).ToArray();

        source.Shuffle(items.AsSpan());

        items.Should().BeEquivalentTo(Enumerable.Range(0, 100));
        items.Should().NotEqual(Enumerable.Range(0, 100));
    }
}
