// <copyright file="VariantAchievementTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Xunit;

/// <summary>
/// The four M5 achievements: By the Numbers (finish a Numbers round), Number Cruncher (a 7+ letter word in Numbers),
/// Codebreaker (every letter on a Cipher board revealed) and Enigma (a 7+ letter word while fewer than 10 letters are
/// revealed). They count in every style that offers the variant; the two long-word feats need a round without hints.
/// </summary>
public sealed class VariantAchievementTests
{
    // S T R A / I N E D / L O P C / M U G H: 16 letters. With seed 0 the Cipher round starts with E, G, N and U revealed.
    private static readonly string[][] _letters = [["S", "T", "R", "A"], ["I", "N", "E", "D"], ["L", "O", "P", "C"], ["M", "U", "G", "H"]];
    private static readonly GameStatistics _stats = new() { TotalRoundsPlayed = 3, RankedRoundsPlayed = 3 };

    public static TheoryData<GameSetup> NumbersSetups => new()
    {
        GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers),
        GameSetup.Tournament(GameMode.Standard, new BoardSeed(9UL), GameVariants.Numbers),
        GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(2), 3, hintsEnabled: false, GameVariants.Numbers),
    };

    public static TheoryData<GameSetup> CipherSetups => new()
    {
        GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher),
        GameSetup.Tournament(GameMode.Standard, new BoardSeed(0UL), GameVariants.Cipher),
        GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(2), 3, hintsEnabled: false, GameVariants.Cipher),
    };

    [Theory]
    [MemberData(nameof(NumbersSetups))]
    public void ByTheNumbers_UnlocksWhenANumbersRoundIsFinished_InEveryStyleThatOffersIt(GameSetup setup)
    {
        GameRound round = Finished(setup, "TRAIN");

        Unlocked(round).Should().Contain("numbers.first");
        RoundEvents.For(round).Should().Contain(RoundEvents.NumbersRoundsFinished);
    }

    [Fact]
    public void ByTheNumbers_IsNotForAQuitOrPlainRound()
    {
        Unlocked(Unfinished(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), "TRAIN")).Should().NotContain("numbers.first");
        Unlocked(Finished(GameSetup.Tournament(GameMode.Standard), "TRAIN")).Should().NotContain("numbers.first");
        Unlocked(Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "TRAIN")).Should().NotContain("numbers.first");
    }

    [Theory]
    [InlineData("STRAINED", true)]
    [InlineData("TRAINED", true)]
    [InlineData("STRAIN", false)]
    public void NumberCruncher_NeedsAWordOfSevenLetters_InNumbers(string word, bool unlocks)
    {
        GameRound round = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), "TEN", word);

        Unlocked(round).Contains("numbers.cruncher").Should().Be(unlocks, $"{word} has {word.Length} letters");
    }

    [Fact]
    public void NumberCruncher_IsNotForAHintedRound_OrAPlainOne()
    {
        GameRound hinted = Finished(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Numbers), "STRAINED");
        hinted.AllPossibleWords = ["STRAINED"];
        GameRound plain = Finished(GameSetup.Tournament(GameMode.Standard), "STRAINED");

        UseHint(hinted);

        Unlocked(hinted).Should().NotContain("numbers.cruncher", "a hint's ghost trail can show a word's whole path");
        Unlocked(plain).Should().NotContain("numbers.cruncher");
    }

    [Theory]
    [MemberData(nameof(CipherSetups))]
    public void Codebreaker_UnlocksWhenEveryLetterOnTheBoardIsRevealed(GameSetup setup)
    {
        GameRound round = Finished(setup, "STRAINED", "CLOMP", "HUG");

        CipherBoard.Replay(round).IsComplete.Should().BeTrue();
        Unlocked(round).Should().Contain("cipher.codebreaker");
    }

    [Fact]
    public void Codebreaker_NeedsEveryBoardLetter_AndAFinishedRound()
    {
        // G starts revealed (seed 0 starts with E, G, N and U), so after STRAINED and CLOMP only H is still hidden.
        GameRound oneHidden = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "STRAINED", "CLOMP");
        GameRound quit = Unfinished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "STRAINED", "CLOMP", "HUG");

        CipherBoard.Replay(oneHidden).IsComplete.Should().BeFalse("H is still hidden");
        CipherBoard.Replay(oneHidden).IsRevealed('H').Should().BeFalse();
        Unlocked(oneHidden).Should().NotContain("cipher.codebreaker");
        Unlocked(quit).Should().NotContain("cipher.codebreaker");
    }

    [Fact]
    public void Codebreaker_CountsOnlyValidWords()
    {
        GameRound round = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "STRAINED", "CLOMP");
        round.AddWordResult(new WordResult("HUG", WordStatus.NotInDictionary, 0));

        Unlocked(round).Should().NotContain("cipher.codebreaker", "a trace that isn't a word reveals nothing");
    }

    [Fact]
    public void Enigma_UnlocksForALongWordFoundEarly_EvenWhenItsOwnLettersTakeTheCountPastTen()
    {
        // Four letters start revealed; STRAINED is found with only those known, and reveals six more (ten in all).
        GameRound round = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "STRAINED");

        RoundEvents.FoundEnigmaWord(round).Should().BeTrue();
        Unlocked(round).Should().Contain("cipher.enigma");
    }

    [Fact]
    public void Enigma_IsNotForALongWordFoundOnceTenLettersAreRevealed()
    {
        // E, G, N and U start revealed. TRAIN reveals T, R, A and I (eight known); DO reveals D and O (ten known).
        GameRound eight = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "TRAIN", "STRAINED");
        GameRound ten = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "TRAIN", "DO", "STRAINED");
        GameRound twelve = Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "TRAIN", "SOLD", "CLAMPED");

        RoundEvents.FoundEnigmaWord(eight).Should().BeTrue("STRAINED came with eight letters known: fewer than ten");
        RoundEvents.FoundEnigmaWord(ten).Should().BeFalse("STRAINED came with ten letters known");
        RoundEvents.FoundEnigmaWord(twelve).Should().BeFalse("CLAMPED came with twelve letters known, and the earlier words are short");
        Unlocked(ten).Should().NotContain("cipher.enigma");
        Unlocked(eight).Should().Contain("cipher.enigma");
    }

    [Fact]
    public void Enigma_IsNotForAHintedRound_OrANumbersRound()
    {
        GameRound hinted = Finished(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Cipher), "STRAINED");
        hinted.AllPossibleWords = ["STRAINED"];
        UseHint(hinted);

        Unlocked(hinted).Should().NotContain("cipher.enigma");
        Unlocked(Finished(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), "STRAINED")).Should().NotContain("cipher.enigma");
    }

    [Fact]
    public void ANumbersOrCipherTournamentRound_CountsEveryClassicFeat_LikeAFreshTournamentRound()
    {
        // The variants change only what the tiles show, so a variant Tournament round is held to the same classic feats.
        foreach (GameVariants variant in new[] { GameVariants.Numbers, GameVariants.Cipher })
        {
            GameRound round = Finished(GameSetup.Tournament(GameMode.Standard, variant), "STRAINED");

            Unlocked(round).Should().Contain(["core.long-word", "core.monster-word", "core.first-words"], variant.ToString());
        }
    }

    [Fact]
    public void TheM5Achievements_AreListed_AndTheirCountersAreShipped()
    {
        AchievementService sut = AchievementTestData.Service();
        string[] keys = ["numbers.first", "numbers.cruncher", "cipher.codebreaker", "cipher.enigma"];

        sut.GetAllAchievements().Select(a => a.Key).Should().Contain(keys);
        foreach (string counter in new[] { RoundEvents.NumbersRoundsFinished, RoundEvents.NumbersLongWords, RoundEvents.CipherFullReveals, RoundEvents.CipherEnigmaWords })
        {
            RoundEvents.AllCounters.Should().Contain(counter);
            AchievementCatalog.Default.FindCounter(counter)!.Kind.Should().Be(CounterKind.Total);
            FeatureAvailability.Shipped.IsAvailable(AchievementCatalog.Default.FindCounter(counter)!.Feature).Should().BeTrue();
        }
    }

    private static GameRound Finished(GameSetup setup, params string[] words)
    {
        GameRound round = Unfinished(setup, out ManualTimeProvider clock, words);
        clock.Advance(setup.TimerDuration ?? TimeSpan.Zero);
        if (setup.IsTimed)
        {
            round.IsOutOfTime.Should().BeTrue();
        }

        return round;
    }

    private static GameRound Unfinished(GameSetup setup, params string[] words) => Unfinished(setup, out _, words);

    private static GameRound Unfinished(GameSetup setup, out ManualTimeProvider clock, params string[] words)
    {
        clock = new ManualTimeProvider(AchievementTestData.Start);
        BoardCell[][] cells = [.. _letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup, clock) { BoardSeed = setup.BoardSeed ?? new BoardSeed(0UL), TotalPossibleWords = 50 };
        foreach (string word in words)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));
        }

        return round;
    }

    private static void UseHint(GameRound round) => round.RecordHint();

    private static List<string> Unlocked(GameRound round) =>
        [.. AchievementTestData.Service().CheckAchievements(round, _stats).Select(a => a.Key)];
}
