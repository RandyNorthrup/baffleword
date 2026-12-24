// <copyright file="BoardSeedTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Tests for <see cref="BoardSeed"/> codes.
/// </summary>
public sealed class BoardSeedTests
{
    private const ulong BaffleSeed = 0xB53DE17701868443UL;
    private const string BaffleCode = "BAFF1EW0RD123";

    // Expected codes are the seed written in base 32, most significant first, with the alphabet
    // 0123456789ABCDEFGHJKMNPQRSTVWXYZ (Crockford, https://www.crockford.com/base32.html).
    [Theory]
    [InlineData(0UL, "0000000000000")]
    [InlineData(1UL, "0000000000001")]
    [InlineData(42UL, "000000000001A")]
    [InlineData(0x0123456789ABCDEFUL, "028T5CY4TQKFF")]
    [InlineData(ulong.MaxValue, "FZZZZZZZZZZZZ")]
    [InlineData(BaffleSeed, BaffleCode)]
    public void Code_KnownSeeds_FormatAndParseBothWays(ulong value, string code)
    {
        var seed = new BoardSeed(value);

        seed.Code.Should().Be(code);
        seed.ToString().Should().Be(code);
        BoardSeed.Parse(code).Should().Be(seed);
    }

    [Fact]
    public void Code_RoundTripsForManySeeds()
    {
        SeededRandomSource source = SeededRandomSource.FromSeed(31);
        IEnumerable<ulong> values = Enumerable.Range(0, 2_000)
            .Select(_ => ((ulong)source.NextUInt32() << 32) | source.NextUInt32())
            .Concat([0UL, 1UL, 31UL, 32UL, (1UL << 60) - 1, 1UL << 60, ulong.MaxValue - 1, ulong.MaxValue]);

        foreach (ulong value in values)
        {
            var seed = new BoardSeed(value);
            string code = seed.Code;

            code.Should().HaveLength(BoardSeed.CodeLength, "every code is exactly {0} symbols", BoardSeed.CodeLength);
            BoardSeed.TryParse(code, out BoardSeed parsed).Should().BeTrue("'{0}' was produced by Code", code);
            parsed.Value.Should().Be(value, "'{0}' must parse back to the seed it came from", code);
        }
    }

    [Theory]
    [InlineData("baff1ew0rd123")]
    [InlineData("BaFf1eW0rD123")]
    [InlineData("BAFF-1EW0-RD123")]
    [InlineData("  baff-1ew0-rd123\t")]
    [InlineData("BAFFLEWORD123")]
    [InlineData("baffleword123")]
    [InlineData("BAFFiEWoRD123")]
    public void Parse_IgnoresCaseHyphensAndWhiteSpaceAndReadsIlOAsDigits(string code)
    {
        BoardSeed.Parse(code).Value.Should().Be(BaffleSeed);
    }

    [Theory]
    [InlineData("BAFF1EW0RD12U", "'U' at position 13")]
    [InlineData("BAFF1EW0RD12u", "'u' at position 13")]
    [InlineData("BAFF 1EW0RD12", "' ' at position 5")]
    [InlineData(" BAFF1EW0RD1*3", "'*' at position 13")]
    [InlineData("BAFF1EW0RD12É", "'É' at position 13")]
    [InlineData("BAFF1EW0RD12ı", "'ı' at position 13")]
    public void Parse_CharacterOutsideTheAlphabet_IsRejectedWithItsPosition(string code, string expected)
    {
        Action act = () => BoardSeed.Parse(code);

        act.Should().Throw<FormatException>().WithMessage($"{expected} is not a board-code character*");
    }

    [Theory]
    [InlineData("BAFF1EW0RD12", 12)]
    [InlineData("BAFF1EW0RD1234", 14)]
    [InlineData("1", 1)]
    [InlineData("---", 0)]
    public void Parse_WrongNumberOfSymbols_IsRejected(string code, int symbols)
    {
        Action act = () => BoardSeed.Parse(code);

        act.Should().Throw<FormatException>()
            .WithMessage($"A board code has 13 characters, not counting hyphens, but this one has {symbols}.");
    }

    [Theory]
    [InlineData("G000000000000", 'G')]
    [InlineData("zzzzzzzzzzzzz", 'z')]
    public void Parse_LeadingSymbolAboveF_IsRejectedAsOutOfRange(string code, char leading)
    {
        Action act = () => BoardSeed.Parse(code);

        act.Should().Throw<FormatException>().WithMessage($"A board code must start with 0-9 or A-F, not '{leading}'.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_EmptyCode_IsRejected(string code)
    {
        Action act = () => BoardSeed.Parse(code);

        act.Should().Throw<FormatException>().WithMessage("A board code cannot be empty.");
    }

    [Fact]
    public void Parse_Null_ThrowsArgumentNullException()
    {
        Action act = () => BoardSeed.Parse(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("code");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BAFF1EW0RD12U")]
    [InlineData("BAFF1EW0RD12")]
    [InlineData("G000000000000")]
    public void TryParse_InvalidCode_ReturnsFalseAndTheDefaultSeed(string? code)
    {
        bool parsed = BoardSeed.TryParse(code, out BoardSeed seed);

        parsed.Should().BeFalse();
        seed.Should().Be(default(BoardSeed));
    }

    [Fact]
    public void Equality_FollowsTheValue()
    {
        var a = new BoardSeed(7);
        var b = new BoardSeed(7);
        var c = new BoardSeed(8);

        (a == b).Should().BeTrue();
        (a != c).Should().BeTrue();
        a.Equals((object)b).Should().BeTrue();
        a.Equals("0000000000007").Should().BeFalse();
        a.GetHashCode().Should().Be(b.GetHashCode());
    }

    [Fact]
    public void CreateRandom_GivesFreshSeeds()
    {
        BoardSeed[] seeds = Enumerable.Range(0, 8).Select(_ => BoardSeed.CreateRandom()).ToArray();

        seeds.Distinct().Should().HaveCount(8, "64 bits of entropy per seed make a repeat vanishingly unlikely");
    }
}
