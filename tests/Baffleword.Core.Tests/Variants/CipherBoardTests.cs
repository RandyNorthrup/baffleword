// <copyright file="CipherBoardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Variants;

using AwesomeAssertions;
using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// A Cipher round's puzzle: its key and start reveals come from the board seed (so a board code brings the whole puzzle
/// back), the start reveals follow the board's size and include two vowels, and only a valid word reveals letters, every
/// one of them, everywhere on the board.
/// </summary>
public sealed class CipherBoardTests
{
    private static readonly string[][] _board4 = [["S", "T", "R", "A"], ["I", "N", "E", "D"], ["L", "O", "P", "C"], ["M", "U", "G", "H"]];

    private static readonly string[][] _board6 =
    [
        ["QU", "A", "R", "T", "S", "E"],
        ["IN", "TH", "O", "L", "D", "B"],
        ["ER", "M", "HE", "C", "K", "P"],
        ["AN", "W", "Y", string.Empty, "G", "F"],
        ["V", "J", "X", "Z", "N", "I"],
        ["E", "O", "U", "S", "T", "R"],
    ];

    [Theory]
    [InlineData(0UL, "EGNU")]
    [InlineData(42UL, "AHIU")]
    [InlineData(0x0A4D6E5F3B2C1907UL, "HIMU")]
    [InlineData(ulong.MaxValue, "DEMU")]
    public void TheStartReveals_OfASeedAndBoard_AreTheGoldenOnes(ulong seed, string revealed)
    {
        // Golden start reveals from the same independent Python port as the golden keys.
        CipherBoard cipher = CipherBoard.Start(Board(_board4), seed);

        string.Concat(cipher.StartReveals).Should().Be(revealed);
        string.Concat(cipher.RevealedLetters()).Should().Be(revealed);
    }

    [Theory]
    [InlineData(7UL, "ADEOUY")]
    [InlineData(0x0A4D6E5F3B2C1907UL, "INRTUV")]
    public void ASuperBoard_StartsWithSixReveals_TwoLetterTilesAndBlockedSquaresIncluded(ulong seed, string revealed)
    {
        GameBoard board = Board(_board6);
        CipherBoard cipher = CipherBoard.Start(board, seed);

        string.Concat(cipher.StartReveals).Should().Be(revealed);
        cipher.BoardLetters.Should().Contain(['Q', 'U', 'H', 'N', 'R'], "both letters of a two-letter tile are on the board");
        string.Concat(cipher.BoardLetters).Should().Be(string.Concat(cipher.BoardLetters.Order()), "board letters are kept A to Z");
        cipher.BoardLetterCount.Should().Be(26, "this hand-made board shows every letter once or more");
    }

    [Theory]
    [InlineData(GameMode.Standard, 4)]
    [InlineData(GameMode.BigBoard, 5)]
    [InlineData(GameMode.SuperBoard, 6)]
    public void EveryRealBoard_StartsWithOneRevealPerRow_AtLeastTwoOfThemVowels_AndNeverTheWholeBoard(GameMode mode, int reveals)
    {
        var generator = new BoardGenerator(NullLogger<BoardGenerator>.Instance);
        SeededRandomSource seeds = SeededRandomSource.FromSeed((ulong)mode + 11UL);
        for (int sample = 0; sample < 300; sample++)
        {
            var seed = new BoardSeed(((ulong)seeds.NextUInt32() << 32) | seeds.NextUInt32());
            GameBoard board = generator.Generate(mode, seed);
            CipherBoard cipher = CipherBoard.Start(board, seed.Value);
            IReadOnlyList<char> letters = CipherBoard.LettersOn(board);
            int boardVowels = letters.Count(letter => CipherBoard.Vowels.Contains(letter, StringComparison.Ordinal));

            CipherBoard.StartRevealsFor(board).Should().Be(reveals);
            cipher.StartReveals.Should().HaveCount(Math.Min(reveals, letters.Count - 1), $"seed {seed.Code}");
            cipher.StartReveals.Should().OnlyContain(letter => letters.Contains(letter), "only letters on the board start revealed");
            cipher.StartReveals.Count(letter => CipherBoard.Vowels.Contains(letter, StringComparison.Ordinal))
                .Should().BeGreaterThanOrEqualTo(Math.Min(CipherBoard.StartVowels, boardVowels), $"seed {seed.Code} reveals two of the board's vowels");
            cipher.IsComplete.Should().BeFalse("something is always left to decode");
        }
    }

    [Fact]
    public void ABoardWithOneVowel_StartsWithIt_AndFillsTheRestWithConsonants()
    {
        string[][] oneVowel = [["B", "C", "D", "F"], ["G", "H", "J", "K"], ["L", "M", "N", "P"], ["Q", "R", "S", "A"]];

        CipherBoard cipher = CipherBoard.Start(Board(oneVowel), 5UL);

        cipher.StartReveals.Should().HaveCount(4).And.Contain('A');
    }

    [Fact]
    public void TheSameBoardAndSeed_AlwaysDealTheSamePuzzle()
    {
        CipherBoard first = CipherBoard.Start(Board(_board4), 123UL);
        CipherBoard second = CipherBoard.Start(Board(_board4), 123UL);

        second.Key.Should().Be(first.Key);
        second.StartReveals.Should().Equal(first.StartReveals);
        CipherBoard.Start(Board(_board4), 124UL).Key.Should().NotBe(first.Key, "another seed deals another key");
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void ACipherRoundsBoardCode_BringsBackTheBoard_TheKeyAndTheStartReveals(GameMode mode)
    {
        // A fresh Cipher round draws its seed; its results share it as a code, and playing the code starts a seeded
        // Cipher round on that seed.
        GameEngine engine = Engine(SeededRandomSource.FromSeed((ulong)mode + 900UL));
        GameRound played = engine.StartRound(GameSetup.Tournament(mode, GameVariants.Cipher));
        CipherBoard original = CipherBoard.Start(played.Board, CipherBoard.SeedFor(played));
        var code = new BoardCode(mode, played.BoardSeed!.Value, played.Setup.DisplayVariant);

        BoardCode shared = BoardCode.Parse(new string([.. code.Text.Select(char.ToLowerInvariant)]));
        GameRound replayed = Engine(SeededRandomSource.FromSeed(1UL)).StartRound(GameSetup.Tournament(shared.Board, shared.Seed, shared.Variant));
        CipherBoard reproduced = CipherBoard.Start(replayed.Board, CipherBoard.SeedFor(replayed));

        code.Text.Should().StartWith("C");
        replayed.Setup.IsCipher.Should().BeTrue("a Cipher code plays Cipher");
        replayed.Setup.IsSeeded.Should().BeTrue();
        Letters(replayed.Board).Should().Equal(Letters(played.Board), "the code names the same board");
        reproduced.Key.Should().Be(original.Key, "the key is drawn from the board seed");
        reproduced.StartReveals.Should().Equal(original.StartReveals);
    }

    [Fact]
    public void AFoundWord_RevealsEveryOneOfItsLetters_EverywhereOnTheBoard()
    {
        CipherBoard cipher = CipherBoard.Start(Board(_board4), 0UL); // starts with E, G, N, U

        IReadOnlyList<char> revealed = cipher.Reveal("STRAINED");

        revealed.Should().Equal(['S', 'T', 'R', 'A', 'I', 'D'], "E and N were already revealed; the rest turn in word order");
        foreach (char letter in "STRAINED")
        {
            cipher.IsRevealed(letter).Should().BeTrue($"{letter} is revealed wherever it is on the board");
        }

        cipher.RevealedCount.Should().Be(10);
        cipher.IsRevealed('C').Should().BeFalse("letters the word doesn't use stay hidden");
        cipher.Reveal("strained").Should().BeEmpty("a word found again reveals nothing new");
    }

    [Fact]
    public void Revealing_IgnoresLettersThatAreNotOnTheBoard()
    {
        CipherBoard cipher = CipherBoard.Start(Board(_board4), 0UL);

        cipher.Reveal("ZEBRA").Should().Equal(['R', 'A'], "Z and B aren't on the board, and E was revealed already");
        cipher.IsRevealed('Z').Should().BeFalse();
        cipher.IsOnBoard('B').Should().BeFalse();
    }

    [Fact]
    public void Replay_RevealsOnlyForValidWords_InTheOrderTheyWereFound()
    {
        GameRound round = Round(_board4, 0UL);
        round.AddWordResult(new WordResult("CLOMP", WordStatus.NotInDictionary, 0));
        round.AddWordResult(new WordResult("HUG", WordStatus.NotOnBoard, 0));
        round.AddWordResult(new WordResult("STRAINED", WordStatus.Valid, 11));
        round.AddWordResult(new WordResult("STRAINED", WordStatus.AlreadyFound, 0));

        CipherBoard cipher = CipherBoard.Replay(round);

        string.Concat(cipher.RevealedLetters()).Should().Be("ADEGINRSTU", "the start reveals and STRAINED, nothing from the invalid traces");
        cipher.IsRevealed('C').Should().BeFalse();
        cipher.IsRevealed('H').Should().BeFalse();
    }

    [Fact]
    public void ThePuzzleIsComplete_WhenEveryLetterOnTheBoardIsRevealed()
    {
        CipherBoard cipher = CipherBoard.Start(Board(_board4), 0UL);

        cipher.Reveal("STRAINED");
        cipher.Reveal("CLOMP");
        cipher.IsComplete.Should().BeFalse("H is still hidden");

        cipher.Reveal("HUG");
        cipher.IsComplete.Should().BeTrue();
        cipher.RevealedCount.Should().Be(cipher.BoardLetterCount).And.Be(16);
    }

    [Fact]
    public void ARoundsSeed_IsItsBoardSeed_OrAStableHashOfItsLetters()
    {
        GameRound seeded = Round(_board4, 77UL);
        var unseeded = new GameRound(Board(_board4), GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher));

        CipherBoard.SeedFor(seeded).Should().Be(77UL);
        unseeded.BoardSeed.Should().BeNull();
        CipherBoard.SeedFor(unseeded).Should().Be(HintService.SeedFor(unseeded), "a round without a seed hashes its letters");
    }

    private static GameBoard Board(string[][] letters) =>
        new([.. letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c, isBlocked: letter.Length == 0)).ToArray())]);

    private static GameRound Round(string[][] letters, ulong seed) =>
        new(Board(letters), GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher)) { BoardSeed = new BoardSeed(seed) };

    private static string[] Letters(GameBoard board) =>
        [.. Enumerable.Range(0, board.Rows).Select(row => string.Join(' ', Enumerable.Range(0, board.Columns).Select(col => board[row, col].Letter)))];

    private static GameEngine Engine(IRandomSource seeds)
    {
        var solver = new Mock<IBoardSolver>();
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns([]);
        return new GameEngine(
            new BoardGenerator(NullLogger<BoardGenerator>.Instance),
            new Mock<IWordValidator>().Object,
            solver.Object,
            new Mock<IScoringService>().Object,
            new ManualTimeProvider(),
            NullLogger<GameEngine>.Instance,
            seeds);
    }
}
