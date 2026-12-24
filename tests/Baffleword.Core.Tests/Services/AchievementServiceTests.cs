// <copyright file="AchievementServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class AchievementServiceTests
{
    private readonly AchievementService _sut = new(NullLogger<AchievementService>.Instance);

    [Fact]
    public void GetAllAchievements_IncludesTheOriginalBoardsAndThePlayableArcade()
    {
        IReadOnlyList<Achievement> achievements = _sut.GetAllAchievements();

        achievements.Should().HaveCount(213);
        achievements.Select(a => a.Id).Should().Contain([.. Enumerable.Range(1, 26), .. Enumerable.Range(101, 18), 262]);
    }

    [Fact]
    public void CheckAchievements_FirstRound_UnlocksFirstWords()
    {
        GameRound round = CreateRoundWithWords("CAT");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "First Words");
    }

    [Fact]
    public void CheckAchievements_20Words_UnlocksWordHoarder()
    {
        GameRound round = CreateRoundWithWordCount(20);
        GameStatistics stats = new() { TotalRoundsPlayed = 5 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Word Hoarder");
    }

    [Fact]
    public void CheckAchievements_100Points_UnlocksCenturion()
    {
        GameRound round = CreateRoundWithScore(100);
        GameStatistics stats = new() { TotalRoundsPlayed = 5 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Centurion");
    }

    [Fact]
    public void CheckAchievements_LongWord_UnlocksLongWord()
    {
        GameRound round = CreateRoundWithWords("ABCDEFG");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Long Word");
    }

    [Fact]
    public void CheckAchievements_MonsterWord_UnlocksMonsterWord()
    {
        GameRound round = CreateRoundWithWords("ABCDEFGH");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Monster Word");
    }

    [Fact]
    public void CheckAchievements_10Rounds_UnlocksDedicated()
    {
        GameRound round = CreateRoundWithWords("CAT");
        GameStatistics stats = new() { TotalRoundsPlayed = 10 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Dedicated");
    }

    [Fact]
    public void CheckAchievements_NoMistakes_UnlocksNoMistakes()
    {
        GameRound round = CreateRoundWithWords("CAT", "DOG", "BAT");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "No Mistakes");
    }

    [Fact]
    public void CheckAchievements_WithInvalidSubmission_DoesNotUnlockNoMistakes()
    {
        GameRound round = CreateRoundWithWords("CAT");
        round.AddWordResult(new WordResult("XYZ", WordStatus.NotInDictionary, 0));
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "No Mistakes");
    }

    [Fact]
    public void CheckAchievements_FiveConsecutiveValid_UnlocksStreakMaster()
    {
        GameRound round = CreateRoundWithWords("AAA", "BBB", "CCC", "DDD", "EEE");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Streak Master");
    }

    [Fact]
    public void CheckAchievements_StreakBrokenByInvalid_DoesNotUnlockStreakMaster()
    {
        GameRound round = CreateRoundWithWords("AAA", "BBB");
        round.AddWordResult(new WordResult("XYZ", WordStatus.NotInDictionary, 0));
        round.AddWordResult(new WordResult("CCC", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("DDD", WordStatus.Valid, 1));
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "Streak Master");
    }

    [Fact]
    public void CheckAchievements_ThreeQuWords_UnlocksQuMaster()
    {
        GameRound round = CreateRoundWithWords("QUEEN", "QUEST", "QUAIL");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Qu Master");
    }

    [Fact]
    public void CheckAchievements_AlreadyUnlocked_DoesNotUnlockAgain()
    {
        GameRound round = CreateRoundWithWords("CAT");
        GameStatistics stats = new() { TotalRoundsPlayed = 1 };

        _sut.CheckAchievements(round, stats);
        IReadOnlyList<Achievement> secondCheck = _sut.CheckAchievements(round, stats);

        secondCheck.Should().NotContain(a => a.Name == "First Words");
    }

    [Fact]
    public void LoadState_RestoresUnlockedAchievements()
    {
        var saved = new List<Achievement>
        {
            new() { Id = 1, Name = "First Words", IsUnlocked = true, UnlockedAt = DateTime.UtcNow },
        };

        _sut.LoadState(saved);

        _sut.GetAllAchievements().First(a => a.Id == 1).IsUnlocked.Should().BeTrue();
    }

    [Fact]
    public void CheckAchievements_500Words_UnlocksVocabularyBuilder()
    {
        GameRound round = CreateRoundWithWords("CAT");
        GameStatistics stats = new() { TotalRoundsPlayed = 50, TotalWordsFound = 500 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Vocabulary Builder");
    }

    [Fact]
    public void CheckAchievements_NewPersonalBest_UnlocksHighRoller()
    {
        GameRound round = CreateRoundWithScore(50);
        GameStatistics stats = new() { TotalRoundsPlayed = 5, RankedRoundsPlayed = 5, HighestRoundScore = 40 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "High Roller");
    }

    [Fact]
    public void CheckAchievements_FirstEverRound_DoesNotUnlockHighRoller()
    {
        // Stats already count this round, so TotalRoundsPlayed = 1 means no earlier round to beat.
        GameRound round = CreateRoundWithScore(50);
        GameStatistics stats = new() { TotalRoundsPlayed = 1, RankedRoundsPlayed = 1, HighestRoundScore = 0 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "High Roller");
    }

    [Fact]
    public void CheckAchievements_TyingPersonalBest_DoesNotUnlockHighRoller()
    {
        GameRound round = CreateRoundWithScore(40);
        GameStatistics stats = new() { TotalRoundsPlayed = 2, RankedRoundsPlayed = 2, HighestRoundScore = 40 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "High Roller");
    }

    [Fact]
    public void CheckAchievements_TenValidWordsWithinFirstMinuteOfPlay_UnlocksSpeedDemon()
    {
        GameRound round = CreateRoundWithTimedWords(Enumerable.Range(1, 10).Select(i => TimeSpan.FromSeconds(i * 6)));
        GameStatistics stats = new() { TotalRoundsPlayed = 3 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Speed Demon");
    }

    [Fact]
    public void CheckAchievements_TenthWordAfterFirstMinuteOfPlay_DoesNotUnlockSpeedDemon()
    {
        TimeSpan[] times = [.. Enumerable.Range(1, 9).Select(i => TimeSpan.FromSeconds(i * 6)), TimeSpan.FromSeconds(61)];
        GameRound round = CreateRoundWithTimedWords(times);
        GameStatistics stats = new() { TotalRoundsPlayed = 3 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "Speed Demon");
    }

    [Fact]
    public void CheckAchievements_WordAtFourSecondsOfPlayAfterLongPause_UnlocksQuickDraw()
    {
        // 2 s play, 120 s pause, 2 s play => the word lands at 4 s of active play.
        var clock = new ManualTimeProvider();
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);
        clock.Advance(TimeSpan.FromSeconds(2));
        round.State = GameRoundState.Paused;
        clock.Advance(TimeSpan.FromSeconds(120));
        round.State = GameRoundState.Playing;
        clock.Advance(TimeSpan.FromSeconds(2));
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1, round.ElapsedPlayTime));
        GameStatistics stats = new() { TotalRoundsPlayed = 3 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().Contain(a => a.Name == "Quick Draw");
    }

    [Fact]
    public void CheckAchievements_FirstValidWordAtSixSecondsOfPlay_DoesNotUnlockQuickDraw()
    {
        GameRound round = CreateRoundWithTimedWords(TimeSpan.FromSeconds(6));
        GameStatistics stats = new() { TotalRoundsPlayed = 3 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "Quick Draw");
    }

    [Fact]
    public void CheckAchievements_InvalidWordWithinFiveSeconds_DoesNotUnlockQuickDraw()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("XYZ", WordStatus.NotInDictionary, 0, TimeSpan.FromSeconds(2)));
        GameStatistics stats = new() { TotalRoundsPlayed = 3 };

        IReadOnlyList<Achievement> unlocked = _sut.CheckAchievements(round, stats);

        unlocked.Should().NotContain(a => a.Name == "Quick Draw");
    }

    private static GameRound CreateRoundWithTimedWords(params IEnumerable<TimeSpan> elapsedPlayTimes)
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        int index = 0;
        foreach (TimeSpan elapsed in elapsedPlayTimes)
        {
            round.AddWordResult(new WordResult($"WORD{index:D3}", WordStatus.Valid, 1, elapsed));
            index++;
        }

        return round;
    }

    private static GameBoard CreateTestBoard()
    {
        string[] letters = ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P"];
        BoardCell[][] cells = new BoardCell[4][];
        for (int row = 0; row < 4; row++)
        {
            cells[row] = new BoardCell[4];
            for (int col = 0; col < 4; col++)
            {
                int i = (row * 4) + col;
                cells[row][col] = new BoardCell(letters[i], row, col);
            }
        }

        return new GameBoard(cells);
    }

    private static GameRound CreateRoundWithWords(params string[] words)
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        foreach (string word in words)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));
        }

        return round;
    }

    private static GameRound CreateRoundWithWordCount(int count)
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        for (int i = 0; i < count; i++)
        {
            round.AddWordResult(new WordResult($"WORD{i:D3}", WordStatus.Valid, 1));
        }

        return round;
    }

    private static GameRound CreateRoundWithScore(int targetScore)
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("TESTWORD", WordStatus.Valid, targetScore));
        return round;
    }
}
