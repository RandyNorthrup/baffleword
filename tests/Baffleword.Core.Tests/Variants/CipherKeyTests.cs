// <copyright file="CipherKeyTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Variants;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Baffleword.Core.Variants;
using Xunit;

/// <summary>
/// A Cipher key is a one-to-one mapping between the 26 letters and the 26 symbols, dealt from the board seed on the
/// cipher's own PCG stream: the same seed always deals the same key, on every platform, and no symbol is ever used for
/// two letters.
/// </summary>
public sealed class CipherKeyTests
{
    [Theory]
    [InlineData(0UL, "3,18,12,2,4,22,0,20,23,24,14,9,25,6,15,10,21,19,8,1,7,11,16,17,5,13")]
    [InlineData(42UL, "10,18,4,6,5,20,19,3,16,25,22,1,13,15,9,2,7,23,14,21,17,0,8,11,24,12")]
    [InlineData(0x0A4D6E5F3B2C1907UL, "20,16,7,14,22,1,24,0,15,17,3,19,10,6,4,2,5,12,11,21,23,18,13,9,8,25")]
    [InlineData(ulong.MaxValue, "16,13,12,4,2,5,21,11,24,0,20,10,23,1,17,25,6,19,3,15,9,22,7,18,8,14")]
    public void TheKeyOfASeed_IsTheGoldenKey(ulong seed, string symbols)
    {
        // Golden keys from an independent Python port of PCG32 on the "CIPHERKY" stream and the Fisher-Yates deal.
        CipherKey key = CipherKey.Draw(SeededRandomSource.FromSeedAndStream(seed, CipherBoard.Stream));

        string.Join(',', key.SymbolsByLetter).Should().Be(symbols);
    }

    [Fact]
    public void EveryKey_IsABijection_SoNoSymbolIsEverUsedTwice()
    {
        SeededRandomSource seeds = SeededRandomSource.FromSeed(2026UL);
        for (int sample = 0; sample < 500; sample++)
        {
            ulong seed = ((ulong)seeds.NextUInt32() << 32) | seeds.NextUInt32();
            CipherKey key = CipherKey.Draw(SeededRandomSource.FromSeedAndStream(seed, CipherBoard.Stream));

            key.SymbolsByLetter.Should().HaveCount(CipherSymbols.Count);
            key.SymbolsByLetter.Should().OnlyHaveUniqueItems($"seed {seed} deals each symbol to one letter");
            key.SymbolsByLetter.Should().OnlyContain(symbol => symbol >= 0 && symbol < CipherSymbols.Count);
            for (char letter = 'A'; letter <= 'Z'; letter++)
            {
                key.LetterOf(key.SymbolOf(letter)).Should().Be(letter, "a symbol stands for exactly one letter");
                key.SymbolOf(char.ToLowerInvariant(letter)).Should().Be(key.SymbolOf(letter));
            }
        }
    }

    [Fact]
    public void TheSameSeed_DealsTheSameKey_AndDifferentSeedsDealDifferentKeys()
    {
        CipherKey first = CipherKey.Draw(SeededRandomSource.FromSeedAndStream(99UL, CipherBoard.Stream));
        CipherKey again = CipherKey.Draw(SeededRandomSource.FromSeedAndStream(99UL, CipherBoard.Stream));

        again.Should().Be(first);
        again.GetHashCode().Should().Be(first.GetHashCode());
        Enumerable.Range(0, 200)
            .Select(i => string.Join(',', CipherKey.Draw(SeededRandomSource.FromSeedAndStream((ulong)i, CipherBoard.Stream)).SymbolsByLetter))
            .Should().OnlyHaveUniqueItems("200 seeds deal 200 different keys");
    }

    [Fact]
    public void TheCipherStream_IsNotTheBoardsStream()
    {
        // Boards are dealt from FromSeed (the default stream); a key on that stream would share the board's draws.
        CipherKey onCipherStream = CipherKey.Draw(SeededRandomSource.FromSeedAndStream(7UL, CipherBoard.Stream));
        CipherKey onBoardStream = CipherKey.Draw(SeededRandomSource.FromSeed(7UL));

        onCipherStream.Should().NotBe(onBoardStream);
    }

    [Fact]
    public void ASymbol_OutsideTheSet_HasNoLetter()
    {
        CipherKey key = CipherKey.Draw(SeededRandomSource.FromSeed(1UL));

        FluentActions.Invoking(() => key.LetterOf(-1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => key.LetterOf(CipherSymbols.Count)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => key.SymbolOf('3')).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void TheSymbols_Are26_EachWithItsOwnName()
    {
        CipherSymbols.Names.Should().HaveCount(CipherSymbols.Count).And.OnlyHaveUniqueItems();
        CipherSymbols.Names.Should().OnlyContain(name => name.Length > 2 && !name.Any(char.IsUpper));
        CipherSymbols.NameOf(5).Should().Be("hourglass");
        FluentActions.Invoking(() => CipherSymbols.NameOf(26)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
