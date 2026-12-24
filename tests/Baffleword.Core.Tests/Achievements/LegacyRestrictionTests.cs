// <copyright file="LegacyRestrictionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The classic 26 under Casual and Custom (M3 decision): per-round score, word-count, word
/// length, speed, streak, accuracy, completion and personal-best feats count Tournament rounds only, because untimed
/// play, hints and easier Custom rules would cheapen them; lifetime totals and "complete a round" feats count every
/// style.
/// </summary>
public sealed class LegacyRestrictionTests
{
    /// <summary>Achievements every play style counts: lifetime totals and round completions.</summary>
    private static readonly int[] _everyStyle = [1, 11, 12, 13, 16, 17, 21, 22];

    /// <summary>Per-round feats only Tournament rounds count.</summary>
    private static readonly int[] _tournamentOnly = [2, 3, 4, 5, 6, 7, 8, 9, 10, 14, 15, 18, 19, 20, 23, 24, 25, 26];

    // Statistics that clear every lifetime threshold, with one earlier ranked round to beat.
    private static readonly GameStatistics _veteran = new()
    {
        TotalRoundsPlayed = 100,
        RankedRoundsPlayed = 2,
        TotalWordsFound = 1000,
        HighestRoundScore = 0,
    };

    [Fact]
    public void TheDecisionTable_CoversAllTwentySix_AndMatchesTheCatalog()
    {
        _everyStyle.Concat(_tournamentOnly).Order().Should().Equal(Enumerable.Range(1, 26));
        foreach (int id in Enumerable.Range(1, 26))
        {
            AchievementDefinition definition = AchievementCatalog.Default.FindById(id)!;
            PlayStyle? expected = _tournamentOnly.Contains(id) ? PlayStyle.Tournament : null;
            (definition.Round?.Style).Should().Be(expected, $"{definition.Key} is {(expected is null ? "counted in every style" : "Tournament-only")}");
        }
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void ATournamentRound_StillUnlocksEveryClassicFeat(GameMode board)
    {
        int[] unlocked = UnlockedIds(Brilliant(GameSetup.Tournament(board)));

        int[] boardOnly = board switch
        {
            GameMode.BigBoard => [22, 24, 26],
            GameMode.SuperBoard => [21, 23, 25],
            _ => [21, 22, 23, 24, 25, 26],
        };
        unlocked.Should().Equal(Enumerable.Range(1, 26).Except(boardOnly));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnUnrankedRound_UnlocksOnlyTheLifetimeAndCompletionFeats(int which)
    {
        GameSetup setup = which switch
        {
            0 => GameSetup.Casual(GameMode.Standard),
            1 => GameSetup.Casual(GameMode.BigBoard),
            2 => GameSetup.Casual(GameMode.SuperBoard),
            3 => GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(1), 3, hintsEnabled: true),
            4 => GameSetup.Custom(GameMode.BigBoard, null, 3, hintsEnabled: false),
            _ => GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: true),
        };

        int[] unlocked = [.. UnlockedIds(Brilliant(setup)).Where(id => id <= 26)];

        int[] expected = setup.Board switch
        {
            GameMode.BigBoard => [1, 11, 12, 13, 16, 17, 21],
            GameMode.SuperBoard => [1, 11, 12, 13, 16, 17, 22],
            _ => [1, 11, 12, 13, 16, 17],
        };
        unlocked.Should().Equal(expected, $"a {setup.PlayStyleKey} round meets every threshold, but only lifetime and completion feats count it");
        unlocked.Should().NotContain(_tournamentOnly);
    }

    [Theory]
    [InlineData(GameMode.Standard, false)]
    [InlineData(GameMode.BigBoard, false)]
    [InlineData(GameMode.SuperBoard, false)]
    [InlineData(GameMode.Standard, true)]
    public void ADailyOrAPracticeRound_UnlocksOnlyTheLifetimeAndCompletionFeats(GameMode board, bool practice)
    {
        // M4 decision: the classic per-round feats stay Tournament-only. A Daily has its own achievements, and a
        // Practice replays a board already seen.
        GameSetup setup = practice
            ? GameSetup.Practice(board, new BoardSeed(5UL))
            : GameSetup.Daily(board, new DateOnly(2026, 10, 20));

        int[] unlocked = [.. UnlockedIds(Brilliant(setup)).Where(id => id <= 26)];

        int[] expected = board switch
        {
            GameMode.BigBoard => [1, 11, 12, 13, 16, 17, 21],
            GameMode.SuperBoard => [1, 11, 12, 13, 16, 17, 22],
            _ => [1, 11, 12, 13, 16, 17],
        };
        unlocked.Should().Equal(expected);
    }

    [Fact]
    public void ABoardCodeRound_IsATournamentRound_ForTheClassicFeats()
    {
        // M4 decision: a seeded round keeps the Tournament style and its official rules, so it counts like one.
        int[] unlocked = [.. UnlockedIds(Brilliant(GameSetup.Tournament(GameMode.Standard, new BoardSeed(5UL)))).Where(id => id <= 26)];

        unlocked.Should().Equal(UnlockedIds(Brilliant(GameSetup.Tournament(GameMode.Standard))).Where(id => id <= 26));
    }

    [Fact]
    public void HighRoller_NeedsAnEarlierRankedRound_NotJustAnyEarlierRound()
    {
        // Five rounds played, but only this one was ranked: there is no Tournament best to beat yet.
        var afterCasualRounds = new GameStatistics { TotalRoundsPlayed = 5, RankedRoundsPlayed = 1, HighestRoundScore = 0 };
        GameRound tournament = AchievementTestData.Round(GameSetup.Tournament(GameMode.Standard), "CAT");

        AchievementTestData.Service().CheckAchievements(tournament, afterCasualRounds).Select(a => a.Key).Should().NotContain("core.high-roller");
    }

    [Fact]
    public void HighRoller_NeverUnlocksFromAnUnrankedRound_HoweverHighItScores()
    {
        var stats = new GameStatistics { TotalRoundsPlayed = 9, RankedRoundsPlayed = 8, HighestRoundScore = 40 };
        GameRound casual = AchievementTestData.Round(GameSetup.Casual(GameMode.Standard));
        casual.AddWordResult(new WordResult("QUIXOTIC", WordStatus.Valid, 999));

        AchievementTestData.Service().CheckAchievements(casual, stats).Select(a => a.Key).Should().NotContain("core.high-roller");
    }

    private static int[] UnlockedIds(GameRound round) =>
        [.. AchievementTestData.Service().CheckAchievements(round, _veteran).Select(a => a.Id).Order()];

    /// <summary>
    /// A round that clears every classic per-round threshold: 31 valid words in a row within the first minute, the first
    /// in under five seconds, three QU words, an eight-letter word, 248 points and the whole board found.
    /// </summary>
    private static GameRound Brilliant(GameSetup setup)
    {
        GameRound round = AchievementTestData.Round(setup);
        List<string> words = ["QUAD", "QUIT", "QUOTE", "STRANGLE"];
        words.AddRange(Enumerable.Range(0, 27).Select(i => "WORD" + ((char)('A' + i)).ToString()));
        for (int i = 0; i < words.Count; i++)
        {
            round.AddWordResult(new WordResult(words[i], WordStatus.Valid, 8, TimeSpan.FromSeconds(1 + i)));
        }

        round.AllPossibleWords = words;
        round.TotalPossibleWords = words.Count;
        return round;
    }
}
