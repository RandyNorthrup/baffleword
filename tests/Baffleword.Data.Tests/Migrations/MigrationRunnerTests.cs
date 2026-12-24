// <copyright file="MigrationRunnerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Migrations;

using AwesomeAssertions;
using Baffleword.Data.Migrations;
using Baffleword.Data.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Behavior of <see cref="MigrationRunner"/> and the schema history on real SQLite files.
/// </summary>
public sealed class MigrationRunnerTests : IDisposable
{
    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task FreshDatabase_MigratesToTheLatestVersion()
    {
        using BafflewordDatabase database = _file.CreateDatabase();

        await database.InitializeAsync();

        int userVersion = _file.UserVersion();
        userVersion.Should().Be(SchemaMigrations.LatestVersion, "every migration commits and records its version");
        database.SupportedSchemaVersion.Should().Be(SchemaMigrations.LatestVersion);

        using SqliteConnection connection = _file.Open();
        IEnumerable<string> highScoreColumns =
        [
            "Id", "Score", "WordsFound", "LongestWord", "CompletionPercentage", "TimerDurationSeconds", "GameMode", "AchievedAt",
            "PlayStyle", "Variants", "Seed",
        ];
        Sql.ColumnNames(connection, "HighScores").Should().Equal(highScoreColumns);
        Sql.ColumnNames(connection, "Achievements").Should().Equal("Id", "Name", "Description", "IsUnlocked", "UnlockedAt", "Key");
        Sql.ColumnNames(connection, "AchievementProgress").Should().Equal("Id", "Counter", "UpdatedAt");
        Sql.ColumnNames(connection, "Settings").Should().Equal("Key", "Value");
        Sql.ColumnNames(connection, "Statistics").Should().Equal("PlayStyle", "GameMode", "Variants", "Key", "Value");
    }

    [Fact]
    public async Task FreshDatabase_NewColumnsHaveTheirDefaultsAndNullability()
    {
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();

        using SqliteConnection connection = _file.Open();
        IReadOnlyList<ColumnInfo> highScores = Sql.Columns(connection, "HighScores");
        highScores.Should().ContainEquivalentOf(new ColumnInfo("GameMode", "TEXT", NotNull: true, "'Standard'"));
        highScores.Should().ContainEquivalentOf(new ColumnInfo("PlayStyle", "TEXT", NotNull: true, "'Tournament'"));
        highScores.Should().ContainEquivalentOf(new ColumnInfo("Variants", "TEXT", NotNull: true, "''"));
        highScores.Should().ContainEquivalentOf(new ColumnInfo("Seed", "TEXT", NotNull: false, null));

        Sql.Columns(connection, "Achievements").Should().ContainEquivalentOf(new ColumnInfo("Key", "TEXT", NotNull: false, null));
        Sql.Columns(connection, "AchievementProgress").Should().BeEquivalentTo(
            [
                new ColumnInfo("Id", "TEXT", NotNull: true, null),
                new ColumnInfo("Counter", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("UpdatedAt", "TEXT", NotNull: false, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Columns(connection, "Statistics").Should().BeEquivalentTo(
            [
                new ColumnInfo("PlayStyle", "TEXT", NotNull: true, "'Tournament'"),
                new ColumnInfo("GameMode", "TEXT", NotNull: true, "''"),
                new ColumnInfo("Variants", "TEXT", NotNull: true, "''"),
                new ColumnInfo("Key", "TEXT", NotNull: true, null),
                new ColumnInfo("Value", "TEXT", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task FreshDatabase_HasTheScoreIndexes()
    {
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();

        using SqliteConnection connection = _file.Open();
        Sql.IndexColumns(connection, "IX_HighScores_Score").Should().Equal("GameMode", "Score DESC");
        Sql.IndexColumns(connection, "IX_HighScores_Setup_Score").Should().Equal("GameMode", "PlayStyle", "Variants", "Score DESC");
    }

    [Fact]
    public void Migrate_FreshDatabase_AppliesEveryMigrationInOrderAndLogsEachOne()
    {
        var logger = new CapturingLogger();
        var runner = new MigrationRunner(SchemaMigrations.Create(logger), logger);
        using SqliteConnection connection = _file.Open();

        MigrationResult result = runner.Migrate(connection);

        result.Should().BeEquivalentTo(new MigrationResult(0, SchemaMigrations.LatestVersion, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13]));
        logger.Messages.Should().ContainInOrder(
            "Information: Applying database migration 1: Initial schema: high scores, achievements, settings and statistics",
            "Information: Applying database migration 2: Setup groundwork: high-score play style, variants and seed; achievement progress and keys",
            "Information: Applying database migration 3: Statistics by setup: play style, board and variants for every lifetime statistic",
            "Information: Applying database migration 4: Daily records: one attempt per date and board, and the Daily streak",
            "Information: Applying database migration 5: Arcade progress: each Level Run level's best result, and every finished run");
        logger.Messages.Should().Contain(message => message.StartsWith("Information: Applied database migration 1 in ", StringComparison.Ordinal));
        logger.Messages.Should().Contain(message => message.StartsWith("Information: Applied database migration 2 in ", StringComparison.Ordinal));
        logger.Messages.Should().Contain(message => message.StartsWith("Information: Applied database migration 3 in ", StringComparison.Ordinal));
        logger.Messages.Should().Contain(message => message.StartsWith("Information: Applied database migration 4 in ", StringComparison.Ordinal));
        logger.Messages.Should().Contain(message => message.StartsWith("Information: Applied database migration 5 in ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rerun_OnACurrentDatabase_IsANoOp()
    {
        using (BafflewordDatabase first = _file.CreateDatabase())
        {
            await first.InitializeAsync();
        }

        string hashBefore = _file.FileSha256();
        var runner = new MigrationRunner(SchemaMigrations.Create(NullLogger.Instance), NullLogger.Instance);

        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = runner.Migrate(connection);
        }

        using (BafflewordDatabase second = _file.CreateDatabase())
        {
            await second.InitializeAsync();
        }

        result.AppliedVersions.Should().BeEmpty("the database is already at the latest version");
        result.StartVersion.Should().Be(SchemaMigrations.LatestVersion);
        result.EndVersion.Should().Be(SchemaMigrations.LatestVersion);
        _file.FileSha256().Should().Be(hashBefore, "a no-op run writes nothing to the file");
    }

    [Fact]
    public async Task Migrations_AreIdempotentOnASchemaThatAlreadyHasTheirChanges()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        _file.Execute("INSERT INTO HighScores (Score, WordsFound, TimerDurationSeconds, AchievedAt, Seed) VALUES (77, 7, 180, '2026-10-20T00:00:00.0000000Z', 'abc')");
        _file.Execute("INSERT INTO Statistics (PlayStyle, GameMode, Variants, Key, Value) VALUES ('Casual', 'BigBoard', '', 'TotalRoundsPlayed', '4')");
        IReadOnlyList<string> schemaBefore;
        IReadOnlyList<string> rowsBefore;
        IReadOnlyList<string> statisticsBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
            rowsBefore = Sql.Rows(connection, "SELECT * FROM HighScores ORDER BY Id");
            statisticsBefore = Sql.Rows(connection, "SELECT * FROM Statistics ORDER BY Key");
        }

        // Forget the version, as a database from before versioning would, and run every step again.
        _file.Execute("PRAGMA user_version = 0");
        var runner = new MigrationRunner(SchemaMigrations.Create(NullLogger.Instance), NullLogger.Instance);
        using SqliteConnection again = _file.Open();

        MigrationResult result = runner.Migrate(again);

        result.AppliedVersions.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13);
        Sql.UserVersion(again).Should().Be(SchemaMigrations.LatestVersion);
        Sql.SchemaText(again).Should().Equal(schemaBefore, "re-applying a migration to a schema that has its changes changes nothing");
        Sql.Rows(again, "SELECT * FROM HighScores ORDER BY Id").Should().Equal(rowsBefore);
        Sql.Rows(again, "SELECT * FROM Statistics ORDER BY Key").Should().Equal(statisticsBefore, "statistics already kept by setup are left alone");
    }

    [Fact]
    public async Task DatabaseAtVersion2_MovesEveryStatisticToTheTournamentScope()
    {
        // Schema version 3 rebuilds Statistics with a setup key; a version 2 database keeps every row, as Tournament.
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version2 = _file.CreateDatabase([all[0], all[1]]))
        {
            await version2.InitializeAsync();
        }

        _file.Execute("INSERT INTO Statistics (Key, Value) VALUES ('TotalRoundsPlayed', '12'), ('TotalScore', '345'), ('LongestWordEver', 'STRANGLE')");
        var runner = new MigrationRunner(all, NullLogger.Instance);
        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = runner.Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(2, SchemaMigrations.LatestVersion, [3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13]));
        using SqliteConnection check = _file.Open();
        Sql.Rows(check, "SELECT PlayStyle, GameMode, Variants, Key, Value FROM Statistics ORDER BY Key").Should().Equal(
            "PlayStyle=Tournament|GameMode=|Variants=|Key=LongestWordEver|Value=STRANGLE",
            "PlayStyle=Tournament|GameMode=|Variants=|Key=TotalRoundsPlayed|Value=12",
            "PlayStyle=Tournament|GameMode=|Variants=|Key=TotalScore|Value=345");
        Sql.TableExists(check, "Statistics_BySetup").Should().BeFalse("the rebuilt table takes the old one's name");
    }

    [Fact]
    public void Migration3_WhenItFailsPartWay_LeavesTheVersion2StatisticsUntouched()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (SqliteConnection connection = _file.Open())
        {
            new MigrationRunner([all[0], all[1]], NullLogger.Instance).Migrate(connection);
        }

        _file.Execute("INSERT INTO Statistics (Key, Value) VALUES ('TotalRoundsPlayed', '12')");
        DelegateMigration failing = DelegateMigration.FailingAfter(
            3,
            "CREATE TABLE Statistics_BySetup (PlayStyle TEXT, GameMode TEXT, Variants TEXT, Key TEXT, Value TEXT)",
            "INSERT INTO Statistics_BySetup SELECT 'Tournament', '', '', Key, Value FROM Statistics",
            "DROP TABLE Statistics");
        using SqliteConnection target = _file.Open();

        Action act = () => new MigrationRunner([all[0], all[1], failing], NullLogger.Instance).Migrate(target);

        act.Should().Throw<DatabaseMigrationException>().Which.SchemaVersion.Should().Be(2);
        Sql.UserVersion(target).Should().Be(2);
        Sql.TableExists(target, "Statistics_BySetup").Should().BeFalse("the failed rebuild is rolled back");
        Sql.Rows(target, "SELECT * FROM Statistics").Should().Equal("Key=TotalRoundsPlayed|Value=12");
    }

    [Fact]
    public async Task DatabaseAtVersion1_ResumesAndAppliesOnlyTheRemainingSteps()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version1 = _file.CreateDatabase([all[0]]))
        {
            await version1.InitializeAsync();
        }

        _file.UserVersion().Should().Be(1);
        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> rowsBefore = ReadV157Data();

        var runner = new MigrationRunner(all, NullLogger.Instance);
        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = runner.Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(1, SchemaMigrations.LatestVersion, [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13]));
        _file.UserVersion().Should().Be(SchemaMigrations.LatestVersion);
        ReadV157Data().Should().Equal(rowsBefore);
        using SqliteConnection check = _file.Open();
        Sql.Rows(check, "SELECT DISTINCT PlayStyle, Variants, Seed FROM HighScores")
            .Should().Equal("PlayStyle=Tournament|Variants=|Seed=NULL");
    }

    [Fact]
    public void Migrate_WhenAStepFails_RollsBackThatStepAndKeepsTheVersion()
    {
        // A v1.5.7 database already at version 1, about to take a step 2 that fails after partial work.
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        _file.Execute("PRAGMA user_version = 1");
        IReadOnlyList<string> rowsBefore = ReadV157Data();
        IReadOnlyList<string> schemaBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
        }

        DelegateMigration failing = DelegateMigration.FailingAfter(
            2,
            "ALTER TABLE HighScores ADD COLUMN PlayStyle TEXT NOT NULL DEFAULT 'Tournament'",
            "CREATE TABLE AchievementProgress (Id TEXT PRIMARY KEY, Counter INTEGER NOT NULL DEFAULT 0)",
            "UPDATE HighScores SET Score = Score + 1000",
            "DELETE FROM Settings");
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        var runner = new MigrationRunner([all[0], failing], NullLogger.Instance);

        using SqliteConnection target = _file.Open();
        Action act = () => runner.Migrate(target);

        DatabaseMigrationException error = act.Should().Throw<DatabaseMigrationException>().Which;
        error.Version.Should().Be(2);
        error.SchemaVersion.Should().Be(1);
        error.InnerException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("Injected failure after partial work");
        failing.ApplyCount.Should().Be(1);

        Sql.UserVersion(target).Should().Be(1, "a failed step must not record its version");
        Sql.ColumnNames(target, "HighScores").Should().NotContain("PlayStyle", "the failed step's ALTER TABLE is rolled back");
        Sql.TableExists(target, "AchievementProgress").Should().BeFalse("the failed step's CREATE TABLE is rolled back");
        Sql.SchemaText(target).Should().Equal(schemaBefore);
        ReadV157Data().Should().Equal(rowsBefore, "the failed step's data changes are rolled back");
    }

    [Fact]
    public void Migrate_AfterAFailedStep_RetriesFromTheLastGoodVersion()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        int next = SchemaMigrations.LatestVersion + 1;
        DelegateMigration failing = DelegateMigration.FailingAfter(next, "CREATE TABLE Partial (Id INTEGER)");
        using SqliteConnection connection = _file.Open();

        Action act = () => new MigrationRunner([.. all, failing], NullLogger.Instance).Migrate(connection);

        act.Should().Throw<DatabaseMigrationException>().Which.SchemaVersion.Should().Be(SchemaMigrations.LatestVersion);
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion, "the steps before the failure stay committed");
        Sql.TableExists(connection, "Partial").Should().BeFalse();

        var fixedStep = new DelegateMigration(next, "Fixed step", (c, t) => Sql.Execute(c, t, "CREATE TABLE Partial (Id INTEGER)"));
        MigrationResult retry = new MigrationRunner([.. all, fixedStep], NullLogger.Instance).Migrate(connection);

        retry.Should().BeEquivalentTo(new MigrationResult(SchemaMigrations.LatestVersion, next, [next]));
        Sql.TableExists(connection, "Partial").Should().BeTrue();
    }

    [Fact]
    public async Task DatabaseNewerThanTheCode_IsRefusedAndLeftUntouched()
    {
        int newer = SchemaMigrations.LatestVersion + 1;
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        _file.Execute($"PRAGMA user_version = {newer}");
        string hashBefore = _file.FileSha256();
        using BafflewordDatabase database = _file.CreateDatabase();

        Func<Task> act = database.InitializeAsync;

        UnsupportedDatabaseVersionException error = (await act.Should().ThrowAsync<UnsupportedDatabaseVersionException>()).Which;
        error.DatabaseVersion.Should().Be(newer);
        error.SupportedVersion.Should().Be(SchemaMigrations.LatestVersion);
        error.Message.Should().Contain($"schema version {newer}").And.Contain("newer Baffleword").And.Contain("not modified");
        _file.UserVersion().Should().Be(newer);
        _file.FileSha256().Should().Be(hashBefore, "refusing a database must not write to it");
    }

    [Fact]
    public void DatabaseWithANegativeVersion_IsRefused()
    {
        _file.Execute("CREATE TABLE Other (Id INTEGER); PRAGMA user_version = -1");
        string hashBefore = _file.FileSha256();
        var runner = new MigrationRunner(SchemaMigrations.Create(NullLogger.Instance), NullLogger.Instance);

        Action act = () =>
        {
            using SqliteConnection connection = _file.Open();
            runner.Migrate(connection);
        };

        act.Should().Throw<UnsupportedDatabaseVersionException>().Which.DatabaseVersion.Should().Be(-1);
        _file.UserVersion().Should().Be(-1);
        _file.FileSha256().Should().Be(hashBefore);
    }

    [Fact]
    public void Runner_RejectsMigrationListsThatAreNotNumberedOneToN()
    {
        var one = new DelegateMigration(1, "one", (_, _) => { });
        var two = new DelegateMigration(2, "two", (_, _) => { });
        var three = new DelegateMigration(3, "three", (_, _) => { });

        ((Action)(() => _ = new MigrationRunner([one, three], NullLogger.Instance))).Should().Throw<ArgumentException>("a gap");
        ((Action)(() => _ = new MigrationRunner([two, one], NullLogger.Instance))).Should().Throw<ArgumentException>("out of order");
        ((Action)(() => _ = new MigrationRunner([one, one], NullLogger.Instance))).Should().Throw<ArgumentException>("a duplicate");
        ((Action)(() => _ = new MigrationRunner([two], NullLogger.Instance))).Should().Throw<ArgumentException>("not starting at 1");
        new MigrationRunner([one, two, three], NullLogger.Instance).LatestVersion.Should().Be(3);
    }

    [Fact]
    public void SchemaMigrations_AreNumberedOneToLatestVersion()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);

        all.Select(migration => migration.Version).Should().Equal(Enumerable.Range(1, SchemaMigrations.LatestVersion));
        all.Should().OnlyContain(migration => !string.IsNullOrWhiteSpace(migration.Description));
    }

    private List<string> ReadV157Data()
    {
        using SqliteConnection connection = _file.Open();
        return [.. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query))];
    }
}
