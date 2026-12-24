// <copyright file="HighScoreRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Integration tests for the <see cref="HighScoreRepository"/> class.
/// </summary>
public sealed class HighScoreRepositoryTests : IDisposable
{
    private const string GameModeFilter = "Standard";
    private readonly SqliteConnection _keepAlive;
    private readonly BafflewordDatabase _db;
    private readonly HighScoreRepository _sut;

    public HighScoreRepositoryTests()
    {
        string connectionString = $"Data Source=HighScoreTest{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        _db = new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance);
        _db.InitializeAsync().GetAwaiter().GetResult();
        _sut = new HighScoreRepository(_db, NullLogger<HighScoreRepository>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        _keepAlive.Dispose();
    }

    [Fact]
    public async Task AddAsync_StoresHighScore()
    {
        var entry = CreateEntry(100);

        await _sut.AddAsync(entry);

        IReadOnlyList<HighScoreEntry> scores = await _sut.GetTopAsync(GameModeFilter, 10);
        scores.Should().ContainSingle();
    }

    [Fact]
    public async Task GetTopAsync_ReturnsInDescendingScoreOrder()
    {
        await _sut.AddAsync(CreateEntry(50));
        await _sut.AddAsync(CreateEntry(100));
        await _sut.AddAsync(CreateEntry(75));

        IReadOnlyList<HighScoreEntry> scores = await _sut.GetTopAsync(GameModeFilter, 10);

        scores.Select(s => s.Score).Should().BeInDescendingOrder();
    }

    [Fact]
    public async Task GetTopAsync_RespectsLimit()
    {
        for (int i = 0; i < 20; i++)
        {
            await _sut.AddAsync(CreateEntry(i * 10));
        }

        IReadOnlyList<HighScoreEntry> scores = await _sut.GetTopAsync(GameModeFilter, 5);

        scores.Should().HaveCount(5);
    }

    [Fact]
    public async Task GetMinimumTopScoreAsync_ReturnsLowestOfTopN()
    {
        await _sut.AddAsync(CreateEntry(100));
        await _sut.AddAsync(CreateEntry(50));
        await _sut.AddAsync(CreateEntry(75));

        int min = await _sut.GetMinimumTopScoreAsync(GameModeFilter, 3);

        min.Should().Be(50);
    }

    [Fact]
    public async Task GetMinimumTopScoreAsync_WhenEmpty_ReturnsZero()
    {
        int min = await _sut.GetMinimumTopScoreAsync(GameModeFilter, 10);

        min.Should().Be(0);
    }

    [Fact]
    public async Task AddAsync_PrunesEntriesBeyond50PerGameMode()
    {
        for (int i = 1; i <= 51; i++)
        {
            await _sut.AddAsync(CreateEntry(i * 10));
        }

        IReadOnlyList<HighScoreEntry> scores = await _sut.GetTopAsync(GameModeFilter, 100);

        scores.Should().HaveCount(50);
        scores.Should().NotContain(s => s.Score == 10, "the lowest score should have been pruned");
    }

    [Fact]
    public async Task AddAsync_GivesTheEntryItsRowId_TheIdGetTopReadsBack()
    {
        // The round's results compare the entry it recorded with its table's leader by id, so the entry
        // must carry the id of the row it became.
        HighScoreEntry lower = CreateEntry(80);
        HighScoreEntry leader = CreateEntry(120);

        await _sut.AddAsync(lower);
        await _sut.AddAsync(leader);

        IReadOnlyList<HighScoreEntry> top = await _sut.GetTopAsync(GameModeFilter, 10);
        lower.Id.Should().BePositive("the entry takes the id of the row it was stored as");
        leader.Id.Should().NotBe(lower.Id);
        top.Select(e => e.Id).Should().Equal([leader.Id, lower.Id], "each recorded entry's id is the id its table reads back");
    }

    [Fact]
    public async Task TiedScores_RankTheEarlierFirst_AndPruneTheLater()
    {
        // A tie with the leader leaves the earlier score in first place, and tied rows show and prune the
        // same way every time.
        HighScoreEntry first = CreateEntry(100);
        HighScoreEntry second = CreateEntry(100);
        await _sut.AddAsync(first);
        await _sut.AddAsync(second);

        (await _sut.GetTopAsync(GameModeFilter, 10)).Select(e => e.Id).Should().Equal(
            [first.Id, second.Id], "of two equal scores the earlier one ranks first");

        var kept = new List<int> { first.Id, second.Id };
        for (int i = 2; i < HighScoreRepository.MaxEntriesPerTable; i++)
        {
            HighScoreEntry tie = CreateEntry(100);
            await _sut.AddAsync(tie);
            kept.Add(tie.Id);
        }

        HighScoreEntry overflow = CreateEntry(100);
        await _sut.AddAsync(overflow);

        (await _sut.GetTopAsync(GameModeFilter, 100)).Select(e => e.Id).Should().Equal(
            kept, "a full table of equal scores keeps the earliest 50, in the order they were set, and prunes the latest");
    }

    private static HighScoreEntry CreateEntry(int score) => new()
    {
        Score = score,
        WordsFound = score / 10,
        CompletionPercentage = score / 100.0,
        LongestWord = "TEST",
        TimerDuration = TimeSpan.FromSeconds(180),
        GameMode = GameMode.Standard,
        AchievedAt = DateTime.UtcNow,
    };
}
