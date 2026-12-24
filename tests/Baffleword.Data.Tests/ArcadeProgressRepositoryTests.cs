// <copyright file="ArcadeProgressRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Arcade progress on SQLite. A level keeps the best of its stars and its score, counts every play and every
/// clear and remembers when it was first cleared, across restarts; finished runs are listed best first; the bests sum
/// each mode up; a row that can't be read is skipped instead of failing the Arcade screens.
/// </summary>
public sealed class ArcadeProgressRepositoryTests : IDisposable
{
    private static readonly DateTime _at = new(2026, 10, 21, 9, 30, 0, DateTimeKind.Utc);

    private readonly TempDatabase _file = new();
    private readonly List<BafflewordDatabase> _databases = [];

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        _file.Dispose();
    }

    [Fact]
    public async Task ALevelPlayedAgain_KeepsItsBestStarsAndScore_CountsEveryPlayAndClear_AndItsFirstClear()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();

        ArcadeLevelRecord failed = await sut.RecordLevelAsync(Level(1, score: 900, stars: 0), _at);
        ArcadeLevelRecord cleared = await sut.RecordLevelAsync(Level(1, score: 2600, stars: 3), _at.AddMinutes(5));
        ArcadeLevelRecord worse = await sut.RecordLevelAsync(Level(1, score: 1800, stars: 2), _at.AddMinutes(9));

        failed.Should().Be(new ArcadeLevelRecord("meadow", 1, 0, 900, 1, 0, null), "a failed level is played, not cleared");
        cleared.Should().Be(new ArcadeLevelRecord("meadow", 1, 3, 2600, 2, 1, _at.AddMinutes(5)));
        worse.Should().Be(new ArcadeLevelRecord("meadow", 1, 3, 2600, 3, 2, _at.AddMinutes(5)), "a worse play keeps the best and the first clear");
        worse.FirstClearedAtUtc.Should().BeIn(DateTimeKind.Utc);
    }

    [Fact]
    public async Task TheBestStarsAndTheBestScore_AreEachTheBestOfAnyPlay()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();

        await sut.RecordLevelAsync(Level(4, score: 3100, stars: 2), _at);
        ArcadeLevelRecord saved = await sut.RecordLevelAsync(Level(4, score: 2900, stars: 3), _at.AddMinutes(1));

        saved.Should().Match<ArcadeLevelRecord>(record => record.BestStars == 3 && record.BestScore == 3100);
    }

    [Fact]
    public async Task Levels_SurviveARestart_InWorldAndLevelOrder()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();
        await sut.RecordLevelAsync(Level(2, score: 1300, stars: 1), _at);
        await sut.RecordLevelAsync(Level(1, score: 2700, stars: 3), _at);
        await sut.RecordLevelAsync(Level(1, score: 2000, stars: 2) with { WorldId = "glacier" }, _at);

        IReadOnlyList<ArcadeLevelRecord> levels = await (await RepositoryAsync()).GetLevelsAsync();

        levels.Select(level => (level.WorldId, level.Level, level.BestStars, level.BestScore)).Should().Equal(
            ("glacier", 1, 2, 2000),
            ("meadow", 1, 3, 2700),
            ("meadow", 2, 1, 1300));
    }

    [Fact]
    public async Task AnImpossibleLevelResult_IsRefused_AndSavesNothing()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();

        await FluentActions.Awaiting(() => sut.RecordLevelAsync(Level(0, score: 100, stars: 1), _at)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => sut.RecordLevelAsync(Level(1, score: 100, stars: 4), _at)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => sut.RecordLevelAsync(Level(1, score: -1, stars: 0), _at)).Should().ThrowAsync<ArgumentOutOfRangeException>();

        (await sut.GetLevelsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task EveryRunField_RoundTrips()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();
        ArcadeRunRecord levelRun = Run(ArcadeMode.LevelRun, 12345) with
        {
            WorldId = "meadow",
            Outcome = ArcadeRunOutcome.Failed,
            LevelsCleared = 3,
            LastLevel = 4,
            WordsFound = 61,
            LongestWord = "STRANGLE",
            BestComboHundredths = 275,
            Fevers = 6,
            LettersUsed = "AEGJLNQRSTXZ",
            PlayTime = TimeSpan.FromSeconds(371.25),
            FinishedAtUtc = _at.AddMinutes(6).AddTicks(1234567),
        };
        ArcadeRunRecord endless = Run(ArcadeMode.Endless, 800);

        await sut.RecordRunAsync(levelRun);
        await sut.RecordRunAsync(endless);

        (await sut.GetTopRunsAsync(ArcadeMode.LevelRun, 10)).Should().ContainSingle().Which.Should().Be(levelRun);
        (await sut.GetTopRunsAsync(ArcadeMode.Endless, 10)).Should().ContainSingle().Which.Should().Be(endless, "an Endless run has no world");
    }

    [Fact]
    public async Task AModesTopRuns_AreItsBestScores_TheEarlierFirstOnATie()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();
        int[] scores = [400, 900, 400, 650];
        for (int i = 0; i < scores.Length; i++)
        {
            await sut.RecordRunAsync(Run(ArcadeMode.Endless, scores[i]) with { FinishedAtUtc = _at.AddMinutes(i) });
        }

        await sut.RecordRunAsync(Run(ArcadeMode.LevelRun, 5000));

        IReadOnlyList<ArcadeRunRecord> top = await sut.GetTopRunsAsync(ArcadeMode.Endless, 3);

        top.Select(run => (run.Score, run.FinishedAtUtc)).Should().Equal((900, _at.AddMinutes(1)), (650, _at.AddMinutes(3)), (400, _at));
        (await sut.GetTopRunsAsync(ArcadeMode.Endless, 0)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheBests_SumUpEachMode()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();
        (await sut.GetBestsAsync()).Should().Be(ArcadeBests.None);

        await sut.RecordRunAsync(Run(ArcadeMode.Endless, 900) with { PlayTime = TimeSpan.FromSeconds(240) });
        await sut.RecordRunAsync(Run(ArcadeMode.Endless, 600) with { PlayTime = TimeSpan.FromSeconds(300.5) });
        await sut.RecordRunAsync(Run(ArcadeMode.LevelRun, 5000) with { WorldId = "meadow", Outcome = ArcadeRunOutcome.Quit });

        (await sut.GetBestsAsync()).Should().Be(new ArcadeBests(2, 900, TimeSpan.FromSeconds(300.5), 1, 5000), "the longest survival need not be the best score");
    }

    [Fact]
    public async Task AnUnreadableRow_IsSkipped_NotFatal()
    {
        ArcadeProgressRepository sut = await RepositoryAsync();
        await sut.RecordLevelAsync(Level(1, score: 2600, stars: 3), _at);
        await sut.RecordRunAsync(Run(ArcadeMode.Endless, 700) with { PlayTime = TimeSpan.FromSeconds(120) });
        _file.Execute("INSERT INTO ArcadeLevels (WorldId, Level, BestStars, FirstClearedAt, UpdatedAt) VALUES ('meadow', 2, 1, 'not a date', '2026-10-21T09:30:00.0000000Z')");
        _file.Execute("INSERT INTO ArcadeRuns (Mode, Seed, Outcome, Score, PlaySeconds, StartedAt, FinishedAt) VALUES ('Endless', 'not a code', 'TimeUp', 999, 500, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:31:00.0000000Z')");
        _file.Execute("INSERT INTO ArcadeRuns (Mode, Seed, Outcome, Score, PlaySeconds, StartedAt, FinishedAt) VALUES ('Endless', 'F88G96N9MAE44', 'Exploded', 998, 500, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:31:00.0000000Z')");
        _file.Execute("INSERT INTO ArcadeRuns (Mode, Seed, Outcome, Score, StartedAt, FinishedAt) VALUES ('LevelRun', 'F88G96N9MAE44', 'Failed', 997, 'not a date', '2026-10-21T09:31:00.0000000Z')");

        (await sut.GetLevelsAsync()).Select(level => level.Level).Should().Equal(1);
        (await sut.GetTopRunsAsync(ArcadeMode.Endless, 10)).Select(run => run.Score).Should().Equal(700);
        (await sut.GetTopRunsAsync(ArcadeMode.LevelRun, 10)).Should().BeEmpty();
        (await sut.GetBestsAsync()).Should().Be(new ArcadeBests(1, 700, TimeSpan.FromSeconds(120), 0, 0), "the bests count only the runs the lists can show");
    }

    private static ArcadeLevelResult Level(int level, int score, int stars) =>
        new() { WorldId = "meadow", Level = level, Score = score, Stars = stars };

    private static ArcadeRunRecord Run(ArcadeMode mode, int score) => new()
    {
        Mode = mode,
        Seed = new BoardSeed(0x0A4D_6E5F_3B2C_1907),
        Outcome = mode == ArcadeMode.Endless ? ArcadeRunOutcome.TimeUp : ArcadeRunOutcome.WorldCleared,
        Score = score,
        StartedAtUtc = _at,
        FinishedAtUtc = _at.AddMinutes(4),
    };

    private async Task<ArcadeProgressRepository> RepositoryAsync()
    {
        BafflewordDatabase database = _file.CreateDatabase();
        _databases.Add(database);
        await database.InitializeAsync();
        return new ArcadeProgressRepository(database, NullLogger<ArcadeProgressRepository>.Instance);
    }
}
