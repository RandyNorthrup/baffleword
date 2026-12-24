// <copyright file="HighScoreRepositorySetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Data;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The setup-keyed <see cref="HighScoreRepository"/> members on a real SQLite file.
/// </summary>
public sealed class HighScoreRepositorySetupTests : IDisposable
{
    private static readonly DateTime _achievedAt = new DateTime(2026, 10, 20, 9, 30, 15, DateTimeKind.Utc).AddTicks(1_234_567);

    private readonly TempDatabase _file = new();
    private readonly BafflewordDatabase _db;
    private readonly HighScoreRepository _sut;

    public HighScoreRepositorySetupTests()
    {
        _db = _file.CreateDatabase();
        _db.InitializeAsync().GetAwaiter().GetResult();
        _sut = new HighScoreRepository(_db, NullLogger<HighScoreRepository>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        _file.Dispose();
    }

    [Fact]
    public async Task AddAsync_WithSetup_RoundTripsEveryFieldIncludingPlayStyleVariantsAndSeed()
    {
        HighScoreEntry entry = CreateEntry(GameMode.BigBoard, 321);
        var key = new HighScoreKey(GameMode.BigBoard, "Casual", "Cipher,Numbers");

        await _sut.AddAsync(entry, key.PlayStyle, key.Variants, "daily-2026-10-20");

        HighScoreRecord stored = (await _sut.GetTopAsync(key, 10)).Should().ContainSingle().Subject;
        stored.Key.Should().Be(key);
        stored.Seed.Should().Be("daily-2026-10-20");
        stored.Entry.Seed.Should().Be("daily-2026-10-20", "the entry carries its seed too, so a table can show each score's board code");
        stored.Entry.Should().BeEquivalentTo(entry, options => options.Excluding(e => e.Id).Excluding(e => e.Seed));
        stored.Entry.Id.Should().BePositive();
        stored.Entry.AchievedAt.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task AddAsync_WithoutASeed_StoresNull()
    {
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 50), "Casual", HighScoreKey.NoVariants, seed: null);

        HighScoreRecord stored = (await _sut.GetTopAsync(new HighScoreKey(GameMode.Standard, "Casual", string.Empty), 10))
            .Should().ContainSingle().Subject;
        stored.Seed.Should().BeNull();
    }

    [Fact]
    public async Task LegacyAddAsync_RecordsATournamentScoreWithNoVariantsAndNoSeed()
    {
        await _sut.AddAsync(CreateEntry(GameMode.SuperBoard, 900));

        HighScoreRecord stored = (await _sut.GetTopAsync(HighScoreKey.Tournament(GameMode.SuperBoard), 10)).Should().ContainSingle().Subject;
        stored.Key.Should().Be(new HighScoreKey(GameMode.SuperBoard, "Tournament", string.Empty));
        stored.Seed.Should().BeNull();
    }

    [Fact]
    public async Task LegacyReads_SeeOnlyTheTournamentTable()
    {
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 100));
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 500), "Casual", HighScoreKey.NoVariants, seed: null);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 400), HighScoreKey.TournamentPlayStyle, "Numbers", seed: null);

        IReadOnlyList<HighScoreEntry> legacy = await _sut.GetTopAsync("Standard", 10);

        legacy.Select(e => e.Score).Should().Equal(100);
        (await _sut.GetMinimumTopScoreAsync("Standard", 1)).Should().Be(100);
    }

    [Fact]
    public async Task GetTopAsync_KeepsEachTableSeparateAndOrdersHighestFirst()
    {
        var casual = new HighScoreKey(GameMode.Standard, "Casual", HighScoreKey.NoVariants);
        var numbers = new HighScoreKey(GameMode.Standard, "Casual", "Numbers");
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 30), casual.PlayStyle, casual.Variants, seed: null);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 90), casual.PlayStyle, casual.Variants, seed: null);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 60), numbers.PlayStyle, numbers.Variants, seed: null);
        await _sut.AddAsync(CreateEntry(GameMode.BigBoard, 70), casual.PlayStyle, casual.Variants, seed: null);

        (await _sut.GetTopAsync(casual, 10)).Select(r => r.Entry.Score).Should().Equal(90, 30);
        (await _sut.GetTopAsync(numbers, 10)).Select(r => r.Entry.Score).Should().Equal(60);
        (await _sut.GetTopAsync(casual with { GameMode = GameMode.BigBoard }, 10)).Select(r => r.Entry.Score).Should().Equal(70);
        (await _sut.GetTopAsync(casual, 1)).Should().ContainSingle();
    }

    [Fact]
    public async Task AddAsync_PrunesOnlyTheTableItAddsTo()
    {
        var casual = new HighScoreKey(GameMode.Standard, "Casual", HighScoreKey.NoVariants);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 5));
        for (int i = 1; i <= HighScoreRepository.MaxEntriesPerTable + 1; i++)
        {
            await _sut.AddAsync(CreateEntry(GameMode.Standard, i * 10), casual.PlayStyle, casual.Variants, seed: null);
        }

        IReadOnlyList<HighScoreRecord> casualScores = await _sut.GetTopAsync(casual, 100);
        casualScores.Should().HaveCount(HighScoreRepository.MaxEntriesPerTable);
        casualScores.Should().NotContain(r => r.Entry.Score == 10, "the lowest Casual score is pruned");
        (await _sut.GetTopAsync("Standard", 100)).Select(e => e.Score).Should().Equal([5], "Tournament scores are not pruned by Casual entries");
    }

    [Fact]
    public async Task GetMinimumTopScoreAsync_WithKey_UsesOnlyThatTable()
    {
        var casual = new HighScoreKey(GameMode.Standard, "Casual", HighScoreKey.NoVariants);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 10));
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 80), casual.PlayStyle, casual.Variants, seed: null);
        await _sut.AddAsync(CreateEntry(GameMode.Standard, 40), casual.PlayStyle, casual.Variants, seed: null);

        (await _sut.GetMinimumTopScoreAsync(casual, 2)).Should().Be(40);
        (await _sut.GetMinimumTopScoreAsync(casual, 3)).Should().Be(0, "fewer than 3 entries exist in the Casual table");
        (await _sut.GetMinimumTopScoreAsync(HighScoreKey.Tournament(GameMode.Standard), 1)).Should().Be(10);
    }

    [Fact]
    public async Task SetupMembers_RejectAKeyWithoutPlayStyleOrVariants()
    {
        HighScoreEntry entry = CreateEntry(GameMode.Standard, 10);

        await FluentActions.Awaiting(() => _sut.AddAsync(entry, " ", HighScoreKey.NoVariants, seed: null)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => _sut.AddAsync(entry, "Casual", null!, seed: null)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _sut.GetTopAsync(default(HighScoreKey), 10)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => _sut.GetMinimumTopScoreAsync(new HighScoreKey(GameMode.Standard, "Casual", null!), 1))
            .Should().ThrowAsync<ArgumentException>();
    }

    private static HighScoreEntry CreateEntry(GameMode mode, int score) => new()
    {
        Score = score,
        WordsFound = score / 10,
        CompletionPercentage = score / 1000.0,
        LongestWord = "QUIXOTIC",
        TimerDuration = TimeSpan.FromSeconds(180),
        GameMode = mode,
        AchievedAt = _achievedAt,
    };
}
