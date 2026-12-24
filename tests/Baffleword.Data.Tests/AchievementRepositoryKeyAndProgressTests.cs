// <copyright file="AchievementRepositoryKeyAndProgressTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Data;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Xunit;

/// <summary>
/// Achievement keys and progress counters in <see cref="AchievementRepository"/> on a real SQLite file.
/// </summary>
public sealed class AchievementRepositoryKeyAndProgressTests : IDisposable
{
    private static readonly DateTime _earlier = new DateTime(2026, 10, 19, 22, 15, 0, DateTimeKind.Utc).AddTicks(42);
    private static readonly DateTime _later = new DateTime(2026, 10, 20, 8, 0, 0, DateTimeKind.Utc).AddTicks(9_999);

    private readonly TempDatabase _file = new();
    private readonly BafflewordDatabase _db;
    private readonly AchievementRepository _sut;

    public AchievementRepositoryKeyAndProgressTests()
    {
        _db = _file.CreateDatabase();
        _db.InitializeAsync().GetAwaiter().GetResult();
        _sut = new AchievementRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _file.Dispose();
    }

    [Fact]
    public async Task SaveAsync_WithKey_RoundTripsTheKeyAndTheAchievement()
    {
        Achievement achievement = CreateAchievement(1, unlocked: true);

        await _sut.SaveAsync(achievement, "first_words");

        AchievementRecord stored = (await _sut.GetAllWithKeysAsync()).Should().ContainSingle().Subject;
        stored.Key.Should().Be("first_words");
        stored.Achievement.Should().BeEquivalentTo(achievement);
    }

    [Fact]
    public async Task LegacySaveAsync_KeepsAKeyAlreadyOnTheRow()
    {
        Achievement achievement = CreateAchievement(4, unlocked: false);
        await _sut.SaveAsync(achievement, "centurion");

        achievement.IsUnlocked = true;
        achievement.UnlockedAt = _later;
        await _sut.SaveAsync(achievement);

        AchievementRecord stored = (await _sut.GetAllWithKeysAsync()).Should().ContainSingle().Subject;
        stored.Key.Should().Be("centurion", "the legacy save only updates the columns it knows");
        stored.Achievement.IsUnlocked.Should().BeTrue();
        stored.Achievement.UnlockedAt.Should().Be(_later);
    }

    [Fact]
    public async Task SaveAsync_WithANullKey_ClearsTheKey()
    {
        Achievement achievement = CreateAchievement(2, unlocked: false);
        await _sut.SaveAsync(achievement, "word_hoarder");

        await _sut.SaveAsync(achievement, key: null);

        (await _sut.GetAllWithKeysAsync()).Should().ContainSingle().Which.Key.Should().BeNull();
    }

    [Fact]
    public async Task GetAllWithKeysAsync_ReturnsRowsInIdOrderWithNullKeysForLegacyRows()
    {
        await _sut.SaveAsync(CreateAchievement(13, unlocked: false));
        await _sut.SaveAsync(CreateAchievement(1, unlocked: true), "first_words");

        IReadOnlyList<AchievementRecord> records = await _sut.GetAllWithKeysAsync();

        records.Select(r => (r.Achievement.Id, r.Key)).Should().Equal((1, "first_words"), (13, (string?)null));
        (await _sut.GetAllAsync()).Select(a => a.Id).Should().Equal(1, 13);
    }

    [Fact]
    public async Task SetProgressAsync_ThenGetProgressAsync_RoundTrips()
    {
        await _sut.SetProgressAsync("words_found_lifetime", 37, _earlier);

        AchievementProgressRecord? progress = await _sut.GetProgressAsync("words_found_lifetime");

        progress.Should().Be(new AchievementProgressRecord("words_found_lifetime", 37, _earlier));
        progress!.UpdatedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task SetProgressAsync_OverwritesTheCounter()
    {
        await _sut.SetProgressAsync("rounds_played", 49, _earlier);

        await _sut.SetProgressAsync("rounds_played", 0, _later);

        (await _sut.GetProgressAsync("rounds_played")).Should().Be(new AchievementProgressRecord("rounds_played", 0, _later));
    }

    [Fact]
    public async Task GetProgressAsync_WhenNeverWritten_ReturnsNull()
    {
        (await _sut.GetProgressAsync("missing")).Should().BeNull();
    }

    [Fact]
    public async Task IncrementProgressAsync_CreatesTheCounterThenAddsToIt()
    {
        long first = await _sut.IncrementProgressAsync("qu_words", 3, _earlier);
        long second = await _sut.IncrementProgressAsync("qu_words", 2, _later);

        first.Should().Be(3);
        second.Should().Be(5);
        (await _sut.GetProgressAsync("qu_words")).Should().Be(new AchievementProgressRecord("qu_words", 5, _later));
    }

    [Fact]
    public async Task GetAllProgressAsync_ReturnsEveryCounterInIdOrder()
    {
        await _sut.SetProgressAsync("b_counter", 2, _earlier);
        await _sut.IncrementProgressAsync("a_counter", 1, _later);

        IReadOnlyList<AchievementProgressRecord> all = await _sut.GetAllProgressAsync();

        all.Should().Equal(
            new AchievementProgressRecord("a_counter", 1, _later),
            new AchievementProgressRecord("b_counter", 2, _earlier));
    }

    [Fact]
    public async Task ProgressMembers_RejectBlankIdsAndNegativeCounts()
    {
        await FluentActions.Awaiting(() => _sut.SetProgressAsync(" ", 1, _earlier)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => _sut.SetProgressAsync("x", -1, _earlier)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => _sut.IncrementProgressAsync("x", -1, _earlier)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => _sut.GetProgressAsync(string.Empty)).Should().ThrowAsync<ArgumentException>();
    }

    private static Achievement CreateAchievement(int id, bool unlocked) => new()
    {
        Id = id,
        Name = $"Achievement {id}",
        Description = $"Test achievement {id}",
        IsUnlocked = unlocked,
        UnlockedAt = unlocked ? _earlier : null,
    };
}
