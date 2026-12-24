// <copyright file="HighScoreTableRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Data;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The core's high-score tables line up with the data layer's keys, and scores round-trip through SQLite in the
/// table of the setup they were set under.
/// </summary>
public sealed class HighScoreTableRepositoryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
    private readonly List<BafflewordDatabase> _databases = [];

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void TournamentTable_IsTheDataLayersTournamentKey(GameMode board)
    {
        HighScoreTableRepository.ToKey(HighScoreTable.Tournament(board)).Should().Be(HighScoreKey.Tournament(board));
        GameSetup.Tournament(board).PlayStyleKey.Should().Be(HighScoreKey.TournamentPlayStyle);
        GameSetup.Tournament(board).VariantsKey.Should().Be(HighScoreKey.NoVariants);
    }

    [Fact]
    public void ToKey_CopiesEveryField()
    {
        var table = new HighScoreTable(GameMode.SuperBoard, "Custom", "Cipher,Seeded");

        HighScoreTableRepository.ToKey(table).Should().Be(new HighScoreKey(GameMode.SuperBoard, "Custom", "Cipher,Seeded"));
    }

    [Fact]
    public async Task Scores_RoundTripThroughSqlite_InTheirSetupsTable()
    {
        HighScoreRepository repository = await CreateRepositoryAsync();
        var service = new HighScoreService(new HighScoreTableRepository(repository), NullLogger<HighScoreService>.Instance);
        GameSetup seeded = GameSetup.Tournament(GameMode.Standard, new BoardSeed(42UL));

        await service.TryRecordScoreAsync(Round(GameSetup.Tournament(GameMode.Standard), 120));
        await service.TryRecordScoreAsync(Round(seeded, 300));
        await service.TryRecordScoreAsync(Round(GameSetup.ForRules(GameMode.Standard, TimeSpan.FromMinutes(1), 3), 500));

        (await service.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.Standard))).Select(e => e.Score).Should().Equal(
            [120], "only the plain Tournament round is in the Tournament table");
        (await repository.GetTopAsync("Standard", 50)).Select(e => e.Score).Should().Equal(
            [120], "the data layer's classic (pre-setup) table is the same Tournament table");

        IReadOnlyList<HighScoreRecord> seededRecords = await repository.GetTopAsync(new HighScoreKey(GameMode.Standard, "Tournament", "Seeded"), 50);
        seededRecords.Should().ContainSingle();
        seededRecords[0].Entry.Score.Should().Be(300);
        seededRecords[0].Seed.Should().Be("000000000001A", "the seed's board code is stored with a seeded score");

        (await service.GetTopScoresAsync(new HighScoreTable(GameMode.Standard, "Custom", string.Empty)))
            .Should().BeEmpty("Custom rounds are unranked: they never write a high-score table");
    }

    [Fact]
    public async Task MinimumTopScore_IsReadPerTable()
    {
        HighScoreRepository repository = await CreateRepositoryAsync();
        var tables = new HighScoreTableRepository(repository);
        for (int i = 1; i <= 3; i++)
        {
            await tables.AddAsync(new HighScoreEntry { Score = i * 10, GameMode = GameMode.BigBoard, LongestWord = "TRAIN", AchievedAt = DateTime.UtcNow }, "Tournament", string.Empty, null);
        }

        (await tables.GetMinimumTopScoreAsync(HighScoreTable.Tournament(GameMode.BigBoard), 3)).Should().Be(10);
        (await tables.GetMinimumTopScoreAsync(HighScoreTable.Tournament(GameMode.BigBoard), 4)).Should().Be(0, "the table has fewer than 4 scores");
        (await tables.GetMinimumTopScoreAsync(HighScoreTable.Tournament(GameMode.SuperBoard), 3)).Should().Be(0, "another board's table is empty");
    }

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best effort: a leftover temp directory does not affect any result.
        }
    }

    private static GameRound Round(GameSetup setup, int score)
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(row => Enumerable.Range(0, 4).Select(col => new BoardCell("A", row, col)).ToArray())
            .ToArray();
        var round = new GameRound(new GameBoard(cells), setup);
        round.AddWordResult(new WordResult("STRAINER", WordStatus.Valid, score));
        return round;
    }

    private async Task<HighScoreRepository> CreateRepositoryAsync()
    {
        Directory.CreateDirectory(_directory);
        string connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_directory, "baffleword.db"), Pooling = false }.ToString();
        var database = new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance);
        _databases.Add(database);
        await database.InitializeAsync();
        return new HighScoreRepository(database, NullLogger<HighScoreRepository>.Instance);
    }
}
