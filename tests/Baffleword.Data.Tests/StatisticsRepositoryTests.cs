// <copyright file="StatisticsRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Integration tests for the <see cref="StatisticsRepository"/> class: statistics are stored per setup scope.
/// </summary>
public sealed class StatisticsRepositoryTests : IDisposable
{
    private static readonly StatisticsScope _tournament = StatisticsScope.For(GameSetup.Tournament(GameMode.Standard));
    private static readonly StatisticsScope _casual = StatisticsScope.For(GameSetup.Casual(GameMode.Standard));

    private readonly SqliteConnection _keepAlive;
    private readonly BafflewordDatabase _db;
    private readonly StatisticsRepository _sut;

    public StatisticsRepositoryTests()
    {
        string connectionString = $"Data Source=StatsTest{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        _db = new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance);
        _db.InitializeAsync().GetAwaiter().GetResult();
        _sut = new StatisticsRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _keepAlive.Dispose();
    }

    [Fact]
    public async Task GetAsync_WhenNotSet_ReturnsNothing()
    {
        IReadOnlyDictionary<string, string> values = await _sut.GetAsync(_tournament);

        values.Should().BeEmpty();
    }

    [Fact]
    public async Task SetAsync_StoresValues()
    {
        await _sut.SetAsync(_tournament, Values(("total_games", "42"), ("total_score", "900")));

        IReadOnlyDictionary<string, string> values = await _sut.GetAsync(_tournament);
        values.Should().Equal(new Dictionary<string, string> { ["total_games"] = "42", ["total_score"] = "900" });
    }

    [Fact]
    public async Task SetAsync_OverwritesExistingValue_AndKeepsTheOtherKeys()
    {
        await _sut.SetAsync(_tournament, Values(("total_games", "10"), ("total_score", "5")));
        await _sut.SetAsync(_tournament, Values(("total_games", "20")));

        IReadOnlyDictionary<string, string> values = await _sut.GetAsync(_tournament);
        values.Should().Equal(new Dictionary<string, string> { ["total_games"] = "20", ["total_score"] = "5" });
    }

    [Fact]
    public async Task Scopes_AreKeptApart()
    {
        await _sut.SetAsync(_tournament, Values(("TotalRoundsPlayed", "3")));
        await _sut.SetAsync(_casual, Values(("TotalRoundsPlayed", "7")));

        (await _sut.GetAsync(_tournament))["TotalRoundsPlayed"].Should().Be("3");
        (await _sut.GetAsync(_casual))["TotalRoundsPlayed"].Should().Be("7");
        IReadOnlyList<StatisticRecord> all = await _sut.GetAllAsync();
        all.Should().BeEquivalentTo(
            [
                new StatisticRecord(_casual, "TotalRoundsPlayed", "7"),
                new StatisticRecord(_tournament, "TotalRoundsPlayed", "3"),
            ]);
    }

    [Fact]
    public async Task SetAsync_WithABadValue_WritesNothing()
    {
        Dictionary<string, string> values = new() { ["ok"] = "1", [" "] = "2" };

        Func<Task> act = () => _sut.SetAsync(_tournament, values);

        await act.Should().ThrowAsync<ArgumentException>();
        (await _sut.GetAsync(_tournament)).Should().BeEmpty();
    }

    private static Dictionary<string, string> Values(params (string Key, string Value)[] values) =>
        values.ToDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal);
}
