// <copyright file="DailyMigrationTests.cs" company="Randy Northrup">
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
/// Schema version 4 adds the Daily records and the streak: new, empty tables, created in one transaction, with every
/// earlier row left exactly as it was (the v1.5.7 fixture included).
/// </summary>
public sealed class DailyMigrationTests : IDisposable
{
    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task AFreshDatabase_HasTheDailyTables_KeyedByDateAndBoard()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        using SqliteConnection connection = _file.Open();
        Sql.Columns(connection, "DailyResults").Should().BeEquivalentTo(
            [
                new ColumnInfo("DailyDate", "TEXT", NotNull: true, null),
                new ColumnInfo("GameMode", "TEXT", NotNull: true, null),
                new ColumnInfo("Seed", "TEXT", NotNull: true, null),
                new ColumnInfo("Outcome", "TEXT", NotNull: true, "'Started'"),
                new ColumnInfo("Score", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("WordsFound", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("TotalWords", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("LongestWord", "TEXT", NotNull: true, "''"),
                new ColumnInfo("StartedAt", "TEXT", NotNull: true, null),
                new ColumnInfo("FinishedAt", "TEXT", NotNull: false, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Rows(connection, "SELECT name FROM pragma_table_info('DailyResults') WHERE pk > 0 ORDER BY pk").Should().Equal("name=DailyDate", "name=GameMode");
        Sql.IndexColumns(connection, "IX_DailyResults_Board_Score").Should().Equal("GameMode", "Score DESC");
        Sql.ColumnNames(connection, "DailyStreak").Should().Equal("Id", "CurrentStreak", "BestStreak", "LastCompletedDate", "UpdatedAt");
    }

    [Fact]
    public async Task TheTablesThemselves_RefuseASecondAttempt_AndASecondStreakRow()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        _file.Execute("INSERT INTO DailyResults (DailyDate, GameMode, Seed, StartedAt) VALUES ('2026-10-20', 'Standard', 'F88G96N9MAE44', '2026-10-20T18:00:00.0000000Z')");
        Action secondAttempt = () => _file.Execute("INSERT INTO DailyResults (DailyDate, GameMode, Seed, StartedAt) VALUES ('2026-10-20', 'Standard', 'F88G96N9MAE44', '2026-10-20T19:00:00.0000000Z')");
        Action secondStreak = () => _file.Execute("INSERT INTO DailyStreak (Id, CurrentStreak, BestStreak) VALUES (2, 1, 1)");

        secondAttempt.Should().Throw<SqliteException>("the primary key is the date and the board");
        secondStreak.Should().Throw<SqliteException>("the streak is a single row");
    }

    [Fact]
    public async Task ADatabaseAtVersion3_TakesStep4AndTheStepsAfter_AndKeepsEveryRow()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version3 = _file.CreateDatabase([all[0], all[1], all[2]]))
        {
            await version3.InitializeAsync();
        }

        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> before = ReadV157Data();
        var runner = new MigrationRunner(all, NullLogger.Instance);

        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = runner.Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(3, SchemaMigrations.LatestVersion, [4, 5, 6, 7, 8, 9, 10, 11, 12, 13]));
        ReadV157Data().Should().Equal(before, "steps 4 and 5 only add tables");
        using SqliteConnection check = _file.Open();
        Sql.Rows(check, "SELECT COUNT(*) AS Count FROM DailyResults").Should().Equal("Count=0");
        Sql.Rows(check, "SELECT COUNT(*) AS Count FROM DailyStreak").Should().Equal("Count=0");
    }

    [Fact]
    public async Task AV157Database_UpgradesToTheLatestVersion_WithEveryRowPreserved_AndNoDailies()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> before = ReadV157Data();

        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        using SqliteConnection connection = _file.Open();
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        ReadV157Data().Should().Equal(before, "every v1.5.7 row survives the upgrade");
        Sql.Rows(connection, "SELECT COUNT(*) AS Count FROM DailyResults").Should().Equal(["Count=0"], "nobody played a Daily before M4");
        Sql.Rows(connection, "SELECT COUNT(*) AS Count FROM DailyStreak").Should().Equal("Count=0");
    }

    [Fact]
    public void Step4_WhenItFailsPartWay_IsRolledBack_AndTheVersion3DatabaseIsUntouched()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (SqliteConnection connection = _file.Open())
        {
            new MigrationRunner([all[0], all[1], all[2]], NullLogger.Instance).Migrate(connection);
        }

        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> before = ReadV157Data();
        IReadOnlyList<string> schemaBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
        }

        DelegateMigration failing = DelegateMigration.FailingAfter(
            4,
            "CREATE TABLE DailyResults (DailyDate TEXT, GameMode TEXT, Seed TEXT, PRIMARY KEY (DailyDate, GameMode))",
            "INSERT INTO DailyResults VALUES ('2026-10-20', 'Standard', 'X')",
            "CREATE TABLE DailyStreak (Id INTEGER PRIMARY KEY)",
            "DELETE FROM HighScores");
        using SqliteConnection target = _file.Open();

        Action act = () => new MigrationRunner([all[0], all[1], all[2], failing], NullLogger.Instance).Migrate(target);

        act.Should().Throw<DatabaseMigrationException>().Which.SchemaVersion.Should().Be(3);
        Sql.UserVersion(target).Should().Be(3);
        Sql.TableExists(target, "DailyResults").Should().BeFalse("the failed step's tables are rolled back");
        Sql.TableExists(target, "DailyStreak").Should().BeFalse();
        Sql.SchemaText(target).Should().Equal(schemaBefore);
        ReadV157Data().Should().Equal(before, "the failed step's data changes are rolled back");
    }

    [Fact]
    public async Task Step4_IsIdempotent_OnADatabaseThatAlreadyHasTheDailyTables()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        _file.Execute("INSERT INTO DailyResults (DailyDate, GameMode, Seed, StartedAt) VALUES ('2026-10-20', 'Standard', 'F88G96N9MAE44', '2026-10-20T18:00:00.0000000Z')");
        _file.Execute("INSERT INTO DailyStreak (Id, CurrentStreak, BestStreak, LastCompletedDate) VALUES (1, 4, 6, '2026-10-20')");
        _file.Execute("PRAGMA user_version = 3");

        using SqliteConnection connection = _file.Open();
        MigrationResult result = new MigrationRunner([.. SchemaMigrations.Create(NullLogger.Instance).Take(4)], NullLogger.Instance).Migrate(connection);

        result.AppliedVersions.Should().Equal(4);
        Sql.Rows(connection, "SELECT DailyDate, GameMode, Outcome FROM DailyResults").Should().Equal("DailyDate=2026-10-20|GameMode=Standard|Outcome=Started");
        Sql.Rows(connection, "SELECT CurrentStreak, BestStreak FROM DailyStreak").Should().Equal("CurrentStreak=4|BestStreak=6");
    }

    private List<string> ReadV157Data()
    {
        using SqliteConnection connection = _file.Open();
        return [.. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query))];
    }
}
