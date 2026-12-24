// <copyright file="LegacySemanticsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The 26 original achievements keep their IDs, names, descriptions, art and exact unlock semantics
/// under the data-driven catalog: the new evaluation matches the pre-M2 integer switch on thousands of
/// generated rounds, with thresholds deliberately hit, missed by one and passed.
/// </summary>
public sealed class LegacySemanticsTests
{
    private static readonly int[] _roundCounts = [0, 1, 2, 9, 10, 11, 49, 50, 51, 99, 100, 101];
    private static readonly int[] _wordTotals = [0, 499, 500, 501, 999, 1000, 1001];
    private static readonly int[] _scoreTargets = [99, 100, 101, 149, 150, 151, 199, 200, 201];
    private static readonly int[] _wordCounts = [0, 1, 4, 5, 9, 10, 19, 20, 21, 24, 25, 26, 29, 30, 31];
    private static readonly WordStatus[] _invalid = [WordStatus.NotInDictionary, WordStatus.NotOnBoard, WordStatus.TooShort, WordStatus.AlreadyFound];

    [Fact]
    public void LegacyAchievements_KeepTheirIdsNamesDescriptionsKeysAndArt()
    {
        IReadOnlyList<AchievementDefinition> legacy = [.. AchievementCatalog.Default.Achievements.Where(a => a.Id <= 26)];

        legacy.Select(a => (a.Id, a.Name, a.Description)).Should().Equal(LegacyAchievementOracle.Definitions);
        legacy.Should().OnlyContain(a =>
            a.Key.StartsWith("core.", StringComparison.Ordinal)
            && a.RequiredFeature == AchievementFeature.Tournament
            && a.Tier == AchievementTier.None
            && !a.IsSecret
            && a.BadgeSlug == $"ach_{a.Id:00}");
        AchievementCatalog.Default.FindById(1)!.Key.Should().Be("core.first-words");
        AchievementCatalog.Default.FindById(1)!.SteamApiName.Should().Be("ACH_CORE_FIRST_WORDS");
    }

    [Fact]
    public void DataDrivenEvaluation_MatchesTheLegacySwitch_OnGeneratedRounds()
    {
        IRandomSource random = SeededRandomSource.FromSeed(20261020);
        List<string> mismatches = [];
        for (int sample = 0; sample < 4000 && mismatches.Count < 10; sample++)
        {
            (GameRound round, GameStatistics stats) = Generate(random);
            AchievementService sut = AchievementTestData.Service();

            int[] actual = [.. sut.CheckAchievements(round, stats).Select(a => a.Id).Order()];
            int[] expected = [.. Enumerable.Range(1, 26).Where(id => LegacyAchievementOracle.IsConditionMet(id, round, stats))];

            if (!actual.SequenceEqual(expected))
            {
                mismatches.Add($"sample {sample}: expected [{string.Join(",", expected)}] got [{string.Join(",", actual)}]");
            }
        }

        mismatches.Should().BeEmpty();
    }

    [Fact]
    public void EveryLegacyAchievement_IsReachedByTheGeneratedRounds()
    {
        // Guards the equivalence test above: every one of the 26 conditions is both met and missed.
        IRandomSource random = SeededRandomSource.FromSeed(20261020);
        HashSet<int> met = [];
        HashSet<int> missed = [];
        for (int sample = 0; sample < 4000; sample++)
        {
            (GameRound round, GameStatistics stats) = Generate(random);
            foreach (int id in Enumerable.Range(1, 26))
            {
                (LegacyAchievementOracle.IsConditionMet(id, round, stats) ? met : missed).Add(id);
            }
        }

        met.Should().HaveCount(26);
        missed.Should().HaveCount(26);
    }

    [Fact]
    public void AnUnlockedLegacyAchievement_NeverUnlocksAgain()
    {
        AchievementService sut = AchievementTestData.Service();
        GameStatistics stats = new() { TotalRoundsPlayed = 10 };

        sut.CheckAchievements(AchievementTestData.Round("CAT"), stats).Select(a => a.Id).Should().Contain([1, 11]);
        sut.CheckAchievements(AchievementTestData.Round("CAT"), stats).Select(a => a.Id).Should().NotContain([1, 11]);
    }

    private static (GameRound Round, GameStatistics Stats) Generate(IRandomSource random)
    {
        GameMode mode = (GameMode)random.NextInt(3);
        int size = mode switch
        {
            GameMode.BigBoard => 5,
            GameMode.SuperBoard => 6,
            _ => 4,
        };

        // The legacy switch described Tournament play, the only play there was; M3 keeps it exact for Tournament rounds.
        var round = new GameRound(AchievementTestData.Board(size), GameSetup.Tournament(mode));

        int validCount = Pick(random, _wordCounts, 0, 40);
        int scoreTarget = Pick(random, _scoreTargets, 0, 260);
        bool cleanRound = random.NextInt(4) == 0;
        int invalidCount = cleanRound ? 0 : Between(random, 0, 6);
        int total = validCount + invalidCount;
        int pointsLeft = scoreTarget;
        int validLeft = validCount;
        double seconds = Between(random, 0, 8);
        for (int i = 0; i < total; i++)
        {
            bool valid = validLeft > 0 && (total - i == validLeft || random.NextInt(5) != 0);
            seconds += random.NextDouble() * (random.NextInt(3) == 0 ? 12 : 4);
            TimeSpan elapsed = TimeSpan.FromSeconds(Math.Round(seconds, 1));
            if (random.NextInt(15) == 0)
            {
                elapsed = TimeSpan.FromSeconds(random.NextInt(3) switch { 0 => 5, 1 => 60, _ => 61 });
            }

            string word = Word(random);
            if (valid)
            {
                validLeft--;
                int points = validLeft == 0 ? Math.Max(0, pointsLeft) : Math.Min(Math.Max(0, pointsLeft), Between(random, 1, 12));
                pointsLeft -= points;
                round.AddWordResult(new WordResult(word, WordStatus.Valid, points, elapsed));
            }
            else
            {
                round.AddWordResult(new WordResult(word, _invalid[random.NextInt(_invalid.Length)], 0, elapsed));
            }
        }

        // Completion: hit 50% and 75% exactly, just under and just over, or anything.
        round.TotalPossibleWords = random.NextInt(6) switch
        {
            0 => validCount * 2,
            1 => (int)Math.Ceiling(validCount / 0.75),
            2 => (validCount * 2) + 1,
            3 => 0,
            _ => validCount + Between(random, 0, 60),
        };

        int rounds = Pick(random, _roundCounts, 0, 130);
        var stats = new GameStatistics
        {
            // Every round of a legacy history was a ranked Tournament round.
            TotalRoundsPlayed = rounds,
            RankedRoundsPlayed = rounds,
            TotalWordsFound = Pick(random, _wordTotals, 0, 1300),
            HighestRoundScore = random.NextInt(3) switch
            {
                0 => round.Score,
                1 => Math.Max(0, round.Score - 1),
                _ => Between(random, 0, 300),
            },
        };

        return (round, stats);
    }

    private static int Pick(IRandomSource random, int[] boundaries, int min, int max) =>
        random.NextInt(2) == 0 ? boundaries[random.NextInt(boundaries.Length)] : Between(random, min, max + 1);

    private static int Between(IRandomSource random, int min, int maxExclusive) => min + random.NextInt(maxExclusive - min);

    private static string Word(IRandomSource random)
    {
        int length = Between(random, 3, 10);
        char[] letters = new char[length];
        for (int i = 0; i < length; i++)
        {
            letters[i] = (char)('A' + random.NextInt(26));
        }

        string word = new(letters);
        return random.NextInt(5) == 0 ? "QU" + word[2..] : word;
    }
}
