// <copyright file="BoardCodeVariantTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// A Numbers or Cipher round's board code names its variant: N or C before the board size, covered by the same check
/// symbol, so the code plays the board in that variant (and a Cipher code brings back the key). Plain codes are
/// unchanged.
/// </summary>
public sealed class BoardCodeVariantTests
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private static readonly BoardSeed _example = BoardSeed.Parse("0K3M9X2QHT7B1");

    [Theory]
    [InlineData(GameMode.Standard, GameVariants.Numbers, "N4-0K3M-9X2Q-HT7B-1S")]
    [InlineData(GameMode.BigBoard, GameVariants.Numbers, "N5-0K3M-9X2Q-HT7B-14")]
    [InlineData(GameMode.SuperBoard, GameVariants.Numbers, "N6-0K3M-9X2Q-HT7B-16")]
    [InlineData(GameMode.Standard, GameVariants.Cipher, "C4-0K3M-9X2Q-HT7B-13")]
    [InlineData(GameMode.BigBoard, GameVariants.Cipher, "C5-0K3M-9X2Q-HT7B-1Y")]
    [InlineData(GameMode.SuperBoard, GameVariants.Cipher, "C6-0K3M-9X2Q-HT7B-1W")]
    public void AVariantCode_IsItsLetterThenThePlainCode_WithItsOwnCheck(GameMode board, GameVariants variant, string text)
    {
        // The check symbols come from an independent Python port of the GF(32) check.
        var code = new BoardCode(board, _example, variant);

        code.Text.Should().Be(text);
        BoardCode.Parse(text).Should().Be(code);
        BoardCode.Parse(text).Variant.Should().Be(variant);
        text.Replace("-", string.Empty, StringComparison.Ordinal).Should().HaveLength(BoardCode.VariantSymbolCount);
    }

    [Fact]
    public void APlainCode_IsUnchanged_AndHasNoVariant()
    {
        var plain = new BoardCode(GameMode.Standard, _example);

        plain.Text.Should().Be("4-0K3M-9X2Q-HT7B-1K");
        plain.Variant.Should().Be(GameVariants.None);
        BoardCode.Parse(plain.Text).Variant.Should().Be(GameVariants.None);
        plain.Should().NotBe(new BoardCode(GameMode.Standard, _example, GameVariants.Cipher), "the same board in Cipher is another code");
    }

    [Fact]
    public void EveryVariantCode_RoundTrips_OnEveryBoard()
    {
        SeededRandomSource random = SeededRandomSource.FromSeed(55UL);
        for (int sample = 0; sample < 200; sample++)
        {
            var seed = new BoardSeed(((ulong)random.NextUInt32() << 32) | random.NextUInt32());
            foreach (GameMode board in Enum.GetValues<GameMode>())
            {
                foreach (GameVariants variant in new[] { GameVariants.Numbers, GameVariants.Cipher })
                {
                    var code = new BoardCode(board, seed, variant);

                    BoardCode.TryParse(code.Text, out BoardCode parsed).Should().BeTrue(code.Text);
                    parsed.Should().Be(code);
                    string typedText = new([.. code.Text.Select(c => c == '-' ? ' ' : char.ToLowerInvariant(c))]);
                    BoardCode.TryParse(typedText, out BoardCode typed).Should().BeTrue(typedText);
                    typed.Should().Be(code, "a variant code forgives case and spacing like any code");
                }
            }
        }
    }

    [Theory]
    [InlineData("C4-0K3M-9X2Q-HT7B-13")]
    [InlineData("N4-0K3M-9X2Q-HT7B-1S")]
    public void EverySingleWrongCharacter_InAVariantCode_IsCaught(string text)
    {
        string symbols = text.Replace("-", string.Empty, StringComparison.Ordinal);
        int caught = 0;
        for (int position = 0; position < symbols.Length; position++)
        {
            foreach (char replacement in Alphabet)
            {
                if (replacement == symbols[position])
                {
                    continue;
                }

                string typo = symbols[..position] + replacement + symbols[(position + 1)..];
                BoardCodeCheck check = BoardCode.Check(typo);
                check.IsValid.Should().BeFalse($"{typo} has one wrong character at {position}");
                caught++;
            }
        }

        caught.Should().Be(16 * 31);
    }

    [Fact]
    public void EverySwapOfTwoDifferentCharacters_InAVariantCode_IsCaught()
    {
        SeededRandomSource random = SeededRandomSource.FromSeed(8UL);
        for (int sample = 0; sample < 40; sample++)
        {
            GameVariants variant = sample % 2 == 0 ? GameVariants.Numbers : GameVariants.Cipher;
            var code = new BoardCode((GameMode)random.NextInt(3), new BoardSeed(((ulong)random.NextUInt32() << 32) | random.NextUInt32()), variant);
            char[] symbols = code.Text.Replace("-", string.Empty, StringComparison.Ordinal).ToCharArray();
            for (int i = 0; i < symbols.Length; i++)
            {
                for (int j = i + 1; j < symbols.Length; j++)
                {
                    if (symbols[i] == symbols[j])
                    {
                        continue;
                    }

                    char[] swapped = (char[])symbols.Clone();
                    (swapped[i], swapped[j]) = (swapped[j], swapped[i]);
                    BoardCode.Check(new string(swapped)).IsValid.Should().BeFalse($"{code.Text} with characters {i} and {j} swapped");
                }
            }
        }
    }

    [Theory]
    [InlineData("C", 1)]
    [InlineData("c4", 2)]
    [InlineData("N4-0K3M", 6)]
    [InlineData("C6-0K3M-9X2Q-HT7B-1", 15)]
    public void AVariantCodeBeingTyped_CountsToSixteen(string typed, int count)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Incomplete);
        check.SymbolCount.Should().Be(count);
        check.Message.Should().Be($"{count} of 16 characters");
    }

    [Theory]
    [InlineData("C7", "A Cipher code's C is followed by the board size: 4, 5 or 6.")]
    [InlineData("NA", "A Numbers code's N is followed by the board size: 4, 5 or 6.")]
    [InlineData("C4-0K3M-9X2Q-HT7B-13X", "That's too long: a Cipher board code has 16 characters, not counting dashes.")]
    [InlineData("N4-0K3M-9X2Q-HT7B-13", "That code doesn't add up. Check it for a typo.")]
    [InlineData("4-0K3M-9X2Q-HT7B-1K7", "That's too long: a board code has 15 characters, not counting dashes.")]
    public void AVariantCodeMistake_IsReportedClearly(string typed, string message)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Invalid);
        check.Message.Should().Be(message);
    }

    [Fact]
    public void OnlyNumbersAndCipher_CanBeACodesVariant()
    {
        Action seeded = () => _ = new BoardCode(GameMode.Standard, _example, GameVariants.Seeded);
        Action both = () => _ = new BoardCode(GameMode.Standard, _example, GameVariants.Numbers | GameVariants.Cipher);

        seeded.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("variant");
        both.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("variant");
    }
}
