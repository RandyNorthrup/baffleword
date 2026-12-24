// <copyright file="BoardCodeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Board codes: the board size and seed with a check symbol, written <c>S-XXXX-XXXX-XXXX-XC</c>. They round-trip,
/// forgive case, dashes, spaces and Crockford's look-alikes, and refuse every single wrong character and every swap.
/// </summary>
public sealed class BoardCodeTests
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    // The example in How to Play and the docs, checked independently (GF(32), x^5 + x^2 + 1, alpha = x).
    private const string Example = "4-0K3M-9X2Q-HT7B-1K";

    [Theory]
    [InlineData(GameMode.Standard, "4-0K3M-9X2Q-HT7B-1K")]
    [InlineData(GameMode.BigBoard, "5-0K3M-9X2Q-HT7B-1E")]
    [InlineData(GameMode.SuperBoard, "6-0K3M-9X2Q-HT7B-1C")]
    public void TheDocumentedExamples_AreTheBoardAndSeedTheyName(GameMode board, string text)
    {
        var code = new BoardCode(board, BoardSeed.Parse("0K3M9X2QHT7B1"));

        code.Text.Should().Be(text);
        code.ToString().Should().Be(text);
        BoardCode.Parse(text).Should().Be(code);
    }

    [Fact]
    public void ACode_IsTheSizeThenTheSeedInFours_WithTheCheckClosingTheLastGroup()
    {
        var code = new BoardCode(GameMode.Standard, new BoardSeed(42UL));

        code.Text.Should().MatchRegex("^4-0000-0000-0001-A[0-9A-HJKMNP-TV-Z]$");
        code.Text.Replace("-", string.Empty, StringComparison.Ordinal).Should().HaveLength(BoardCode.SymbolCount);
        code.Text[2..].Replace("-", string.Empty, StringComparison.Ordinal)[..13].Should().Be(new BoardSeed(42UL).Code);
    }

    [Fact]
    public void EveryCode_RoundTrips_OnEveryBoard()
    {
        SeededRandomSource random = SeededRandomSource.FromSeed(2026UL);
        ulong[] edges = [0UL, 1UL, ulong.MaxValue, 0x8000000000000000UL, 0x0FFFFFFFFFFFFFFFUL];
        IEnumerable<ulong> seeds = edges.Concat(Enumerable.Range(0, 300).Select(_ => ((ulong)random.NextUInt32() << 32) | random.NextUInt32()));

        foreach (ulong value in seeds)
        {
            foreach (GameMode board in Enum.GetValues<GameMode>())
            {
                var code = new BoardCode(board, new BoardSeed(value));

                BoardCode.TryParse(code.Text, out BoardCode parsed).Should().BeTrue(code.Text);
                parsed.Should().Be(code, code.Text);
            }
        }
    }

    [Theory]
    [InlineData("4-0k3m-9x2q-ht7b-1k")]
    [InlineData("40K3M9X2QHT7B1K")]
    [InlineData("4 0K3M 9X2Q HT7B 1K")]
    [InlineData("  4-0K3M-9X2Q-HT7B-1K  ")]
    [InlineData("4–0K3M—9X2Q‐HT7B‑1K")]
    [InlineData("4-OK3M-9X2Q-HT7B-1K")]
    [InlineData("4-0K3M-9X2Q-HT7B-IK")]
    [InlineData("4-0K3M-9X2Q-HT7B-lk")]
    [InlineData("4--0K3M - 9X2Q\tHT7B\n1K")]
    public void TypingSlips_ThatCrockfordForgives_StillReadTheCode(string typed)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Valid, typed);
        check.Code.Should().Be(BoardCode.Parse(Example));
    }

    [Fact]
    public void EverySingleWrongCharacter_IsCaught()
    {
        string symbols = Example.Replace("-", string.Empty, StringComparison.Ordinal);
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
                BoardCode.Check(typo).Status.Should().Be(BoardCodeStatus.Invalid, $"{typo} has one wrong character at {position}");
                caught++;
            }
        }

        caught.Should().Be(15 * 31);
    }

    [Fact]
    public void EverySwapOfTwoDifferentCharacters_IsCaught_NextToEachOtherOrNot()
    {
        SeededRandomSource random = SeededRandomSource.FromSeed(7UL);
        int caught = 0;
        for (int sample = 0; sample < 40; sample++)
        {
            var code = new BoardCode((GameMode)random.NextInt(3), new BoardSeed(((ulong)random.NextUInt32() << 32) | random.NextUInt32()));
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
                    BoardCodeCheck check = BoardCode.Check(new string(swapped));
                    string because = $"{code.Text} with characters {i} and {j} swapped";

                    // A swap is never played. It reads as a typo, unless it put N or C (a Numbers or Cipher code's first
                    // symbol) in front of a board size: then it reads as an unfinished Numbers or Cipher code instead.
                    check.IsValid.Should().BeFalse(because);
                    if (check.Status != BoardCodeStatus.Invalid)
                    {
                        check.Status.Should().Be(BoardCodeStatus.Incomplete, because);
                        swapped[0].Should().BeOneOf([BoardCode.NumbersSymbol, BoardCode.CipherSymbol], because);
                    }

                    caught++;
                }
            }
        }

        caught.Should().BeGreaterThan(40 * 90, "every sampled code has most of its 105 pairs differ");
    }

    [Theory]
    [InlineData("4-0K3M-9X2Q-HT7B-1U", "Board codes never use U. Check it for a typo.")]
    [InlineData("4-0K3M-9X2Q-HT7B-1*", "'*' can't be in a board code. Codes use 0-9 and A-Z (except U).")]
    [InlineData("3-0K3M-9X2Q-HT7B-1K", "A board code starts with its board size (4, 5 or 6), or with N or C and then the size for a Numbers or Cipher board.")]
    [InlineData("A", "A board code starts with its board size (4, 5 or 6), or with N or C and then the size for a Numbers or Cipher board.")]
    [InlineData("4-0K3M-9X2Q-HT7B-1K7", "That's too long: a board code has 15 characters, not counting dashes.")]
    [InlineData("4-0K3M-9X2Q-HT7B-1J", "That code doesn't add up. Check it for a typo.")]
    public void AMistake_IsReportedClearly_AsSoonAsItIsCertain(string typed, string message)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Invalid);
        check.IsError.Should().BeTrue();
        check.Message.Should().Be(message);
        check.Code.Should().BeNull();
    }

    [Theory]
    [InlineData("4", 1)]
    [InlineData("4-0K3M", 5)]
    [InlineData("4-0K3M-9X2Q-HT7B-1", 14)]
    [InlineData("6 abcd", 5)]
    public void AnUnfinishedCode_IsNotAnError_AndCountsItsCharacters(string typed, int count)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Incomplete);
        check.IsError.Should().BeFalse();
        check.SymbolCount.Should().Be(count);
        check.Message.Should().Be($"{count} of 15 characters");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NothingTyped_IsEmpty(string? typed)
    {
        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Empty);
        check.Message.Should().BeEmpty();
        BoardCode.TryParse(typed, out _).Should().BeFalse();
    }

    [Fact]
    public void ACodeWhoseCheckAddsUp_ButWhoseSeedCanNotExist_IsRefused()
    {
        // The seed's first symbol carries 4 bits, so it is 0-F. A code that starts its seed with G can only be made by
        // hand; give it a matching check symbol and it is still refused.
        int[] symbols = [4, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        string typed = string.Concat(symbols.Select(s => Alphabet[s])) + Alphabet[CheckSymbol(symbols)];

        BoardCodeCheck check = BoardCode.Check(typed);

        check.Status.Should().Be(BoardCodeStatus.Invalid);
        check.Message.Should().Be("That isn't a board code Baffleword makes. Check it for a typo.");
    }

    [Fact]
    public void Parse_ExplainsWhatIsWrong()
    {
        Action wrong = () => BoardCode.Parse("4-0K3M-9X2Q-HT7B-1J");
        Action empty = () => BoardCode.Parse(" ");
        Action none = () => BoardCode.Parse(null!);

        wrong.Should().Throw<FormatException>().WithMessage("That code doesn't add up. Check it for a typo.");
        empty.Should().Throw<FormatException>().WithMessage("A board code cannot be empty.");
        none.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void TheSameSeed_OnAnotherBoard_IsAnotherCode()
    {
        var seed = new BoardSeed(123456789UL);

        new[] { GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard }
            .Select(board => new BoardCode(board, seed).Text)
            .Should().OnlyHaveUniqueItems().And.SatisfyRespectively(
                standard => standard.Should().StartWith("4-"),
                big => big.Should().StartWith("5-"),
                super => super.Should().StartWith("6-"));
    }

    [Fact]
    public void AnUnknownBoard_IsRefused()
    {
        Action act = () => _ = new BoardCode((GameMode)7, new BoardSeed(1UL));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // An independent oracle for the check symbol: Horner's rule over GF(32) with x^5 + x^2 + 1, then one more alpha.
    private static int CheckSymbol(int[] symbols)
    {
        static int Alpha(int value) => ((value << 1) & 0x20) != 0 ? (value << 1) ^ 0x25 : value << 1;
        int value = 0;
        foreach (int symbol in symbols)
        {
            value = Alpha(value) ^ symbol;
        }

        return Alpha(value);
    }
}
