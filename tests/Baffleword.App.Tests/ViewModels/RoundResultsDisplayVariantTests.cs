// <copyright file="RoundResultsDisplayVariantTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Results of a Numbers or Cipher round: they name the variant, a Cipher round says how much of the key was revealed
/// and shows the whole key (marking the letters never revealed), and the board code keeps the variant.
/// </summary>
public sealed class RoundResultsDisplayVariantTests
{
    private const ulong Seed = 0x5EED_CAFEUL;

    private static readonly string[] _rows = ["CATS", "DOGE", "RINB", "LMPQ"];

    private readonly RoundResultsViewModel _sut = new(new Mock<INavigationService>().Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);

    [Fact]
    public void CipherResults_NameTheVariant_SayHowMuchWasRevealed_AndShowTheWholeKey()
    {
        GameRound round = Round(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "CAT", "DOG");
        CipherBoard expected = CipherBoard.Start(round.Board, Seed);
        expected.Reveal("CAT");
        expected.Reveal("DOG");

        _sut.LoadResults(round);

        _sut.IsCipher.Should().BeTrue();
        _sut.IsNumbers.Should().BeFalse();
        _sut.VariantName.Should().Be("Cipher");
        _sut.SubtitleText.Should().Be("Tournament · Cipher · Standard");
        _sut.CipherKeyEntries.Select(entry => entry.Letter).Should().Equal("ABCDEGILMNOPQRST", "every letter on the board, A to Z");
        _sut.CipherKeyEntries.Should().OnlyContain(entry => entry.IsRevealed, "the results show the whole key");
        _sut.CipherKeyEntries.Should().OnlyContain(entry => entry.Symbol == expected.Key.SymbolOf(entry.Letter));
        _sut.CipherKeyEntries.Where(entry => entry.WasMissed).Select(entry => entry.Letter)
            .Should().Equal(expected.BoardLetters.Where(letter => !expected.IsRevealed(letter)), "the letters never revealed are marked");
        _sut.CipherKeyEntries.Where(entry => "CATDOG".Contains(entry.Letter, StringComparison.Ordinal)).Should().OnlyContain(entry => !entry.WasMissed);
        _sut.CipherSummaryText.Should().Be(string.Create(CultureInfo.InvariantCulture, $"You revealed {expected.RevealedCount} of the board's 16 letters."));
        expected.RevealedCount.Should().BeLessThan(16, "control: this round left letters hidden");
        _sut.IsCipherSolved.Should().BeFalse();
    }

    [Fact]
    public void ACipherRound_ThatRevealedEveryLetter_IsSolved()
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "CATS", "DOGE", "RINB", "LMPQ"));

        _sut.IsCipherSolved.Should().BeTrue();
        _sut.CipherSummaryText.Should().Be("You revealed all 16 of the board's letters.");
        _sut.CipherKeyEntries.Should().OnlyContain(entry => !entry.WasMissed);
    }

    [Fact]
    public void NumbersResults_NameTheVariant_AndShowNoKey()
    {
        _sut.LoadResults(Round(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Numbers), "CAT"));

        _sut.IsNumbers.Should().BeTrue();
        _sut.IsCipher.Should().BeFalse();
        _sut.VariantName.Should().Be("Numbers");
        _sut.SubtitleText.Should().Be("Custom · Numbers · Standard");
        _sut.CipherKey.Should().BeNull();
        _sut.CipherKeyEntries.Should().BeEmpty();
        _sut.CipherSummaryText.Should().BeEmpty();
    }

    [Fact]
    public void APlainRound_NamesNoVariant()
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard), "CAT"));

        _sut.VariantName.Should().BeEmpty();
        _sut.IsNumbers.Should().BeFalse();
        _sut.IsCipher.Should().BeFalse();
        _sut.SubtitleText.Should().Be("Tournament · Standard");
    }

    [Theory]
    [InlineData(GameVariants.Numbers)]
    [InlineData(GameVariants.Cipher)]
    public void TheBoardCode_KeepsTheVariant_SoItPlaysTheSameRoundAgain(GameVariants variant)
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard, new BoardSeed(Seed), variant), "CAT"));

        _sut.HasBoardCode.Should().BeTrue();
        BoardCode.TryParse(_sut.BoardCodeText, out BoardCode code).Should().BeTrue();
        code.Should().Be(new BoardCode(GameMode.Standard, new BoardSeed(Seed), variant));
    }

    private static GameRound Round(GameSetup setup, params string[] found)
    {
        BoardCell[][] cells = [.. _rows.Select((row, r) => row.Select((letter, c) => new BoardCell(letter.ToString(), r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup) { BoardSeed = setup.BoardSeed ?? new BoardSeed(Seed) };
        foreach (string word in found)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));
        }

        round.AllPossibleWords = [.. found];
        round.TotalPossibleWords = found.Length;
        return round;
    }
}
