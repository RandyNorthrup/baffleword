// <copyright file="GameViewModelVariantsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The game screen in Numbers and Cipher rounds: what the tiles and the traced word show, the found-words list, and the
/// Cipher reveals (only for a valid word, every letter everywhere, with the effect, the sound and the key), which an
/// invalid trace or a hint never gives.
/// </summary>
public sealed class GameViewModelVariantsTests : IDisposable
{
    // S T A R / E N I L / T O P S / D Qu E R: the Numbers board, with a QU tile.
    private static readonly string[][] _numbersBoard = [["S", "T", "A", "R"], ["E", "N", "I", "L"], ["T", "O", "P", "S"], ["D", "Qu", "E", "R"]];

    // S T R A / I N E D / L O P C / M U G H: the Cipher board. With seed 0 the round starts with E, G, N and U revealed.
    private static readonly string[][] _cipherBoard = [["S", "T", "R", "A"], ["I", "N", "E", "D"], ["L", "O", "P", "C"], ["M", "U", "G", "H"]];

    private static readonly int[][] _quote = [[3, 1], [2, 1], [2, 0], [1, 0]];
    private static readonly int[][] _star = [[0, 0], [0, 1], [0, 2], [0, 3]];
    private static readonly int[][] _trade = [[0, 1], [0, 2], [0, 3], [1, 3], [1, 2]];
    private static readonly int[][] _tin = [[0, 1], [1, 0], [1, 1]];
    private static readonly int[][] _lop = [[2, 0], [2, 1], [2, 2]];

    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAchievementService> _achievements = new();
    private readonly Mock<IStatisticsService> _statistics = new();
    private readonly Mock<IAudioManager> _audio = new();
    private readonly Mock<ISoundEffectPlayer> _sounds = new();
    private readonly RecordingFxService _effects = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly List<GameViewModel> _created = [];
    private GameRound? _round;

    public GameViewModelVariantsTests()
    {
        _audio.Setup(a => a.SoundEffects).Returns(_sounds.Object);
        _statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        _achievements.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>())).Returns([]);
        _effects.SetBoardLayout(FxBoardLayout.Grid(0, 0, 4, 4, 56, 6));
    }

    [Fact]
    public void ANumbersRound_ShowsEveryTilesNumbers_ATwoLetterTileWithAMiddleDot()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), _numbersBoard, ["STAR", "QUOTE"]);

        sut.IsNumbers.Should().BeTrue();
        sut.IsCipher.Should().BeFalse();
        sut.StyleName.Should().Be("Tournament · Numbers");
        sut.Tiles.Should().OnlyContain(tile => tile.IsNumbers && tile.ShowsText && tile.CipherCells.Count == 0);
        string[] expected = ["19", "20", "1", "18", "5", "14", "9", "12", "20", "15", "16", "19", "4", "17·21", "5", "18"];
        sut.Tiles.Select(tile => tile.DisplayText).Should().Equal(expected);
        Tile(sut, 3, 1).SpokenName.Should().Be("17 and 21");
        Tile(sut, 3, 1).Letter.Should().Be("QU", "words are still built from the tile's letters");
    }

    [Fact]
    public void ANumbersRound_ShowsTheWordBeingTracedAsNumbers_AndListsFoundWordsInLetters()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), _numbersBoard, ["STAR", "QUOTE"]);

        Begin(sut, _quote);

        sut.CurrentWord.Should().Be("QUOTE", "the word itself is still built from letters");
        sut.CurrentWordText.Should().Be("17·21 15 20 5", "the traced word shows each tile's numbers");
        sut.ShowsWordText.Should().BeTrue();
        sut.CurrentWordTokens.Should().BeEmpty();

        sut.EndDragSelection();

        sut.FoundWords.Select(word => word.Word).Should().Equal("QUOTE");
        sut.GroupedFoundWords.Should().ContainSingle().Which.ShowsNumbers.Should().BeTrue("a Numbers round lists each word with its numbers");
        sut.CurrentWordText.Should().BeEmpty();
    }

    [Fact]
    public void ANumbersRound_HandlesAnInvalidTraceExactlyLikeAPlainRound()
    {
        GameViewModel numbers = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), _numbersBoard, ["QUOTE"]);
        Trace(numbers, _star);
        string numbersFeedback = numbers.LastSubmissionFeedback;
        List<FxCommandKind> numbersEffects = [.. _effects.Commands.Select(c => c.Kind)];
        _effects.Clear();

        GameViewModel plain = Start(GameSetup.Tournament(GameMode.Standard), _numbersBoard, ["QUOTE"]);
        Trace(plain, _star);

        numbersFeedback.Should().Be("Not a word!").And.Be(plain.LastSubmissionFeedback);
        numbersEffects.Should().Equal(_effects.Commands.Select(c => c.Kind), "the same effects play for an invalid trace");
        numbersEffects.Should().Contain(FxCommandKind.WordRejected).And.NotContain(FxCommandKind.TilesRevealed);
        numbers.FoundWords.Should().BeEmpty();
    }

    [Fact]
    public void ACipherRound_StartsWithItsStartRevealsShown_AndEveryOtherLetterAsItsSymbol()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0UL);
        CipherBoard cipher = sut.Cipher!;

        sut.IsCipher.Should().BeTrue();
        sut.StyleName.Should().Be("Tournament · Cipher");
        string.Concat(cipher.StartReveals).Should().Be("EGNU");
        sut.ShowsCipherKey.Should().BeTrue();
        sut.CipherKey!.SummaryText.Should().Be("4 of 16 letters revealed");
        foreach (TileViewModel tile in sut.Tiles)
        {
            CipherCellViewModel cell = tile.CipherCells.Should().ContainSingle().Subject;
            tile.ShowsText.Should().BeFalse("a Cipher tile shows its cell, not its letter");
            tile.DisplayText.Should().BeEmpty();
            cell.Symbol.Should().Be(cipher.Key.SymbolOf(cell.Letter));
            cell.IsRevealed.Should().Be("EGNU".Contains(cell.Letter, StringComparison.Ordinal), $"{cell.Letter}");
            tile.SpokenName.Should().Be(cell.IsRevealed ? tile.Letter : CipherSymbols.NameOf(cell.Symbol) + " symbol", "a hidden letter is never named");
        }
    }

    [Fact]
    public void ACipherRound_ShowsTheTracedWordAsTheTilesDo_SoTracingNeverGivesALetterAway()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0UL);
        CipherKey key = sut.Cipher!.Key;

        Begin(sut, [[1, 1], [1, 2], [0, 2], [0, 3]]); // N E R A: N and E are revealed

        sut.CurrentWordText.Should().BeEmpty("a Cipher round never shows the traced word as text");
        sut.ShowsWordText.Should().BeFalse();
        sut.CurrentWordTokens.Should().Equal(
            new WordTokenViewModel("NE", -1),
            new WordTokenViewModel(string.Empty, key.SymbolOf('R')),
            new WordTokenViewModel(string.Empty, key.SymbolOf('A')));
    }

    [Fact]
    public void AValidWord_RevealsEveryOneOfItsLetters_EverywhereOnTheBoard_WithTheEffectTheSoundAndTheKey()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0UL);
        _effects.Clear();

        Trace(sut, _trade);

        sut.Cipher!.RevealedCount.Should().Be(8);
        foreach (char letter in "TRADE")
        {
            sut.Tiles.Where(tile => tile.Letter[0] == letter).Should().OnlyContain(tile => !tile.HasHiddenLetter, $"{letter} is revealed on every tile");
        }

        TilesRevealedCommand revealed = _effects.CommandsOf<TilesRevealedCommand>().Should().ContainSingle().Subject;
        revealed.Tiles.Should().Equal(
            [_effects.BoardLayout.Tiles[2], _effects.BoardLayout.Tiles[7], _effects.BoardLayout.Tiles[1], _effects.BoardLayout.Tiles[3]],
            "R, D, T and A turn, nearest to where the word ended first (E was already revealed)");
        _sounds.Verify(s => s.Play(SoundEffect.CipherReveal), Times.Once, "a reveal plays its own glyph tink");
        _sounds.Verify(s => s.Play(SoundEffect.HintChime, It.IsAny<SoundPlayOptions>()), Times.Never, "the hint chime is no longer borrowed");
        sut.LastSubmissionFeedback.Should().Be("+1 pt! Revealed T, R, A, D", "one point reads pt");
        sut.CipherKey!.SummaryText.Should().Be("8 of 16 letters revealed");
        sut.CipherKey.Entries.Take(8).Select(entry => entry.LetterText).Should().Equal("A", "D", "E", "G", "N", "R", "T", "U");
        sut.CipherKey.Entries.Where(entry => entry.IsNew).Select(entry => entry.Letter).Should().Equal('A', 'D', 'R', 'T');
        sut.CipherKey.Entries.Skip(8).Should().OnlyContain(entry => entry.LetterText == "?", "hidden letters show a question mark");
        sut.FoundWords.Select(word => word.Word).Should().Equal("TRADE");
    }

    [Fact]
    public void AnInvalidTrace_RevealsNothing()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0UL);
        string before = string.Concat(sut.Cipher!.RevealedLetters());
        _effects.Clear();

        Trace(sut, _tin);

        sut.LastSubmissionFeedback.Should().Be("Not a word!");
        string.Concat(sut.Cipher.RevealedLetters()).Should().Be(before, "a trace that isn't a word reveals no letter");
        _effects.CommandsOf<TilesRevealedCommand>().Should().BeEmpty();
        _effects.CommandsOf<WordRejectedCommand>().Should().ContainSingle("an invalid trace shakes as it always has");
        sut.Tiles.Count(tile => tile.HasHiddenLetter).Should().Be(12);
        sut.CipherKey!.SummaryText.Should().Be("4 of 16 letters revealed");
        _sounds.Verify(s => s.Play(SoundEffect.CipherReveal), Times.Never);
    }

    [Fact]
    public void AWordFoundAgain_RevealsNothingMore()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0UL);
        Trace(sut, _trade);
        _effects.Clear();

        Trace(sut, _trade);

        sut.LastSubmissionFeedback.Should().Be("Already found!");
        _effects.CommandsOf<TilesRevealedCommand>().Should().BeEmpty();
        sut.Cipher!.RevealedCount.Should().Be(8);
    }

    [Fact]
    public void Hints_PointAtAWord_ButNeverRevealALetter()
    {
        GameViewModel sut = Start(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Cipher), _cipherBoard, ["TRADE", "LOP"], seed: 0UL);
        string before = string.Concat(sut.Cipher!.RevealedLetters());
        int hidden = sut.Tiles.Count(tile => tile.HasHiddenLetter);
        _effects.Clear();

        sut.HintCommand.Execute(null);
        sut.HintCommand.Execute(null);
        sut.HintCommand.Execute(null);

        sut.HintsUsed.Should().Be(3);
        sut.CurrentHint.Should().NotBeNull();
        sut.CurrentHint.Tier.Should().Be(HintTier.FullPath);
        string.Concat(sut.Cipher.RevealedLetters()).Should().Be(before, "a hint never reveals a letter for free");
        sut.Tiles.Count(tile => tile.HasHiddenLetter).Should().Be(hidden);
        _effects.CommandsOf<TilesRevealedCommand>().Should().BeEmpty();
        _effects.CommandsOf<HintPulseCommand>().Should().NotBeEmpty("the hint still points at a word");
        sut.HintText.Should().NotContain(sut.CurrentHint.Word, "the hinted word is never shown");
        sut.CipherKey!.SummaryText.Should().Be("4 of 16 letters revealed");
    }

    [Fact]
    public void RevealingTheLastLetter_SolvesTheCipher()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE", "LOP", "SIN", "MUG", "ECH"], seed: 0UL);

        Trace(sut, _trade);
        Trace(sut, _lop);
        Trace(sut, [[0, 0], [1, 0], [1, 1]]);
        Trace(sut, [[3, 0], [3, 1], [3, 2]]);
        sut.Cipher!.IsComplete.Should().BeFalse("C and H are still hidden");
        _sounds.Verify(s => s.Play(SoundEffect.CipherSolved), Times.Never);
        _sounds.Invocations.Clear();

        Trace(sut, [[1, 2], [2, 3], [3, 3]]);

        sut.Cipher.IsComplete.Should().BeTrue();
        sut.Tiles.Should().OnlyContain(tile => !tile.HasHiddenLetter);
        sut.CipherKey!.IsComplete.Should().BeTrue();
        sut.CipherKey.SummaryText.Should().Be("All 16 letters revealed");
        sut.LastSubmissionFeedback.Should().Be("+1 pt! Cipher solved: every letter is revealed.");
        _sounds.Verify(s => s.Play(SoundEffect.CipherSolved), Times.Once, "solving the Cipher plays its unlock flourish");
        _sounds.Verify(s => s.Play(SoundEffect.CipherReveal), Times.Never, "the flourish takes the last reveal's place");
    }

    [Fact]
    public void TheKeyComesFromTheRoundsBoardSeed_SoTheBoardCodeBringsItBack()
    {
        GameViewModel first = Start(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0x5EEDUL);
        GameViewModel replay = Start(GameSetup.Tournament(GameMode.Standard, new BoardSeed(0x5EEDUL), GameVariants.Cipher), _cipherBoard, ["TRADE"], seed: 0x5EEDUL);

        replay.Cipher!.Key.Should().Be(first.Cipher!.Key);
        replay.Cipher.StartReveals.Should().Equal(first.Cipher.StartReveals);
        replay.Tiles.Select(tile => tile.CipherCells[0].Symbol).Should().Equal(first.Tiles.Select(tile => tile.CipherCells[0].Symbol));
    }

    [Fact]
    public void APlainRound_ShowsLettersAsAlways()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard), _numbersBoard, ["QUOTE"]);

        sut.IsNumbers.Should().BeFalse();
        sut.IsCipher.Should().BeFalse();
        sut.ShowsCipherKey.Should().BeFalse();
        sut.StyleName.Should().Be("Tournament");
        sut.Tiles.Select(tile => tile.DisplayText).Should().Equal(sut.Tiles.Select(tile => tile.Letter));
        Begin(sut, _quote);
        sut.CurrentWordText.Should().Be("QUOTE");
    }

    public void Dispose()
    {
        foreach (GameViewModel vm in _created)
        {
            vm.Dispose();
        }
    }

    private static TileViewModel Tile(GameViewModel vm, int row, int column) => vm.Tiles.Single(t => t.Row == row && t.Column == column);

    private static void Begin(GameViewModel vm, int[][] path)
    {
        vm.BeginDragSelection(Tile(vm, path[0][0], path[0][1]));
        foreach (int[] cell in path.Skip(1))
        {
            vm.ExtendDragSelection(Tile(vm, cell[0], cell[1]));
        }
    }

    private static void Trace(GameViewModel vm, int[][] path)
    {
        Begin(vm, path);
        vm.EndDragSelection();
    }

    private static GameBoard Board(string[][] letters) =>
        new([.. letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())]);

    private GameViewModel Start(GameSetup setup, string[][] letters, string[] words, ulong seed = 1UL)
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(e => e.StartRound(It.IsAny<GameSetup>())).Returns((GameSetup s) =>
        {
            // As the engine does, every round carries the seed of its board.
            _round = new GameRound(Board(letters), s, _clock) { BoardSeed = s.BoardSeed ?? new BoardSeed(seed) };
            if (GameEngine.SolvesAtStart(s))
            {
                _round.AllPossibleWords = words;
                _round.TotalPossibleWords = words.Length;
            }

            return _round;
        });
        engine.Setup(e => e.SubmitWord(It.IsAny<string>())).Returns((string word) =>
        {
            string upper = word.ToUpperInvariant();
            WordStatus status = WordStatus.NotInDictionary;
            if (words.Contains(upper))
            {
                status = _round!.HasBeenSubmitted(upper) ? WordStatus.AlreadyFound : WordStatus.Valid;
            }

            var result = new WordResult(upper, status, status == WordStatus.Valid ? 1 : 0);
            _round!.AddWordResult(result);
            return result;
        });

        var vm = new GameViewModel(
            engine.Object,
            _navigation.Object,
            _achievements.Object,
            new Mock<IAchievementRepository>().Object,
            new Mock<IHighScoreService>().Object,
            _statistics.Object,
            _audio.Object,
            new FakeGameSession(setup),
            new Mock<IToastService>().Object,
            _effects,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance,
            new HintService());
        _created.Add(vm);
        return vm;
    }
}
