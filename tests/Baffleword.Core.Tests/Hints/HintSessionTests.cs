// <copyright file="HintSessionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Hints;

using AwesomeAssertions;
using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// Hints: one button escalates per word (start tile, then length and opening, then the full path), finding the word
/// resets the hint, found words are never hinted, every hint counts, and the same board and requests always give the
/// same hints.
/// </summary>
public sealed class HintSessionTests
{
    // S T A R / E N I L / T O P S / D Qu E R
    private static readonly string[][] _letters =
    [
        ["S", "T", "A", "R"],
        ["E", "N", "I", "L"],
        ["T", "O", "P", "S"],
        ["D", "Qu", "E", "R"],
    ];

    private static readonly string[] _words = ["RAIL", "SPOT", "STAR", "TONE", "QUOTE", "STAIN"];

    private readonly HintService _service = new();

    [Fact]
    public void Request_EscalatesForTheSameWord_StartTileThenOpeningThenFullPath()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);

        Hint first = hints.Request()!;
        Hint second = hints.Request()!;
        Hint third = hints.Request()!;
        Hint fourth = hints.Request()!;

        first.Tier.Should().Be(HintTier.StartTile);
        second.Tier.Should().Be(HintTier.Opening);
        third.Tier.Should().Be(HintTier.FullPath);
        fourth.Tier.Should().Be(HintTier.FullPath, "after the full path, asking again shows it again");
        new[] { second.Word, third.Word, fourth.Word }.Should().OnlyContain(word => word == first.Word, "the hint escalates per word");
        first.RevealedPath.Should().Equal(first.StartTile);
        first.ShowsLength.Should().BeFalse();
        second.RevealedPath.Should().Equal(first.Path.Take(2));
        second.ShowsLength.Should().BeTrue();
        third.RevealedPath.Should().Equal(first.Path);
        round.HintsUsed.Should().Be(4, "every request that gives a hint counts");
        hints.HintsUsed.Should().Be(4);
    }

    [Fact]
    public void TheHintedPath_TracesTheHintedWord()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);

        while (hints.Request() is { } hint)
        {
            string.Concat(hint.Path.Select(cell => cell.Letter)).Should().Be(hint.Word);
            hint.Path.Zip(hint.Path.Skip(1)).Should().OnlyContain(step => step.First.IsAdjacentTo(step.Second));
            hint.Length.Should().Be(hint.Word.Length);
            Find(round, hint.Word);
            hints.OnWordFound(hint.Word).Should().BeTrue();
        }

        round.HintsUsed.Should().Be(_words.Length);
    }

    [Fact]
    public void FindingTheHintedWord_ResetsTheHint_AndTheNextHintIsANewWordFromItsStartTile()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);
        Hint hinted = hints.Request()!;
        hints.Request();

        Find(round, hinted.Word);
        bool reset = hints.OnWordFound(hinted.Word);

        reset.Should().BeTrue();
        hints.Current.Should().BeNull("finding the hinted word resets the hint");
        Hint next = hints.Request()!;
        next.Word.Should().NotBe(hinted.Word);
        next.Tier.Should().Be(HintTier.StartTile);
    }

    [Fact]
    public void FindingAnotherWord_KeepsTheHint()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);
        Hint hinted = hints.Request()!;
        string other = _words.First(word => word != hinted.Word);

        Find(round, other);

        hints.OnWordFound(other).Should().BeFalse();
        hints.Current.Should().Be(hinted);
        hints.Request()!.Tier.Should().Be(HintTier.Opening);
    }

    [Fact]
    public void AWordFoundWithoutBeingReported_IsStillNeverEscalated()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);
        Hint hinted = hints.Request()!;

        Find(round, hinted.Word);
        Hint next = hints.Request()!;

        next.Word.Should().NotBe(hinted.Word, "a found word is never hinted, even before the session hears of it");
        next.Tier.Should().Be(HintTier.StartTile);
    }

    [Fact]
    public void Hints_NeverPointAtAFoundWord()
    {
        GameRound round = Casual();
        Find(round, "STAR");
        Find(round, "QUOTE");
        Find(round, "RAIL");
        HintSession hints = _service.Start(round);
        List<string> hinted = [];

        // Bounded, so a session that keeps offering found words fails here instead of looping forever.
        for (int request = 0; request < 20 && hints.Request() is { } hint; request++)
        {
            hinted.Add(hint.Word);
            Find(round, hint.Word);
            hints.OnWordFound(hint.Word);
        }

        hinted.Should().BeEquivalentTo(["SPOT", "TONE", "STAIN"], "only the words still to find are hinted, each once");
        hints.CanHint.Should().BeFalse("every word has been found");
        round.HintsUsed.Should().Be(3);
    }

    [Fact]
    public void Hints_AreDeterministic_ForTheSameBoardAndRequests()
    {
        List<string> first = HintOrder(Casual());
        List<string> second = HintOrder(Casual());

        first.Should().Equal(second);
        first.Should().BeEquivalentTo(_words);
        HintService.SeedFor(Casual()).Should().Be(HintService.SeedFor(Casual()));
    }

    [Fact]
    public void ASeededRound_DrawsItsHintsFromItsBoardSeed()
    {
        var seed = new BoardSeed(0xB53DE17701868443UL);
        var round = new GameRound(Board(), GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 4, hintsEnabled: true)) { AllPossibleWords = _words };
        var seeded = new GameRound(Board(), new GameSetup(GameMode.Standard, PlayStyle.Custom, GameVariants.Seeded, seed, TimeSpan.FromMinutes(3), 4, hintsEnabled: true)) { AllPossibleWords = _words };

        HintService.SeedFor(seeded).Should().Be(seed.Value);
        HintService.SeedFor(round).Should().NotBe(seed.Value);
        new HintSession(seeded, 7UL).Seed.Should().Be(7UL);
    }

    [Fact]
    public void NoWordsLeft_GivesNoHint_AndCountsNothing()
    {
        GameRound round = Casual();
        foreach (string word in _words)
        {
            Find(round, word);
        }

        HintSession hints = _service.Start(round);

        hints.CanHint.Should().BeFalse();
        hints.Request().Should().BeNull();
        round.HintsUsed.Should().Be(0);
    }

    [Fact]
    public void APausedRound_GivesNoHint()
    {
        GameRound round = Casual();
        HintSession hints = _service.Start(round);
        round.State = GameRoundState.Paused;

        hints.Request().Should().BeNull();
        round.HintsUsed.Should().Be(0);
    }

    [Fact]
    public void Request_NeverHintsAQuietWord()
    {
        string[][] letters = [["D", "Y", "K", "E"], ["R", "T", "L", "S"], ["N", "A", "I", "O"], ["P", "B", "M", "C"]];
        var round = new GameRound(Board(letters), GameSetup.Casual(GameMode.Standard)) { AllPossibleWords = ["DYKE", "DYKES"] };

        _service.Start(round).Request().Should().BeNull("the player may trace these words, but the game doesn't ask for them");
    }

    [Fact]
    public void ATournamentRound_NeverHasHints()
    {
        var tournament = new GameRound(Board(), GameSetup.Tournament(GameMode.Standard)) { AllPossibleWords = _words };

        Action act = () => _service.Start(tournament);

        act.Should().Throw<ArgumentException>().WithMessage("Hints are not allowed in this Tournament round.*");
    }

    [Fact]
    public void ACustomRoundWithHintsOff_HasNoHints()
    {
        var custom = new GameRound(Board(), GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false)) { AllPossibleWords = _words };

        Action act = () => _service.Start(custom);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AnUnsolvedBoard_CannotBeHinted()
    {
        var unsolved = new GameRound(Board(), GameSetup.Casual(GameMode.Standard));

        Action act = () => _service.Start(unsolved);

        act.Should().Throw<ArgumentException>().WithMessage("Hints need the board's words*");
    }

    private static List<string> HintOrder(GameRound round)
    {
        HintSession hints = new HintService().Start(round);
        List<string> order = [];
        while (hints.Request() is { } hint)
        {
            order.Add(hint.Word);
            Find(round, hint.Word);
            hints.OnWordFound(hint.Word);
        }

        return order;
    }

    private static void Find(GameRound round, string word) => round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));

    private static GameRound Casual() => new(Board(), GameSetup.Casual(GameMode.Standard)) { AllPossibleWords = _words };

    private static GameBoard Board() => Board(_letters);

    private static GameBoard Board(string[][] letters) =>
        new([.. letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())]);
}
