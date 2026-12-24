// <copyright file="ArcadeMigrationTests.cs" company="Randy Northrup">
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
/// Schema version 5 adds the Arcade's progress: two new, empty tables (each level's best result, keyed by world
/// and level, and every finished run), created in one transaction, with every earlier row left exactly as it was. The
/// step runs forward only; a failure part way rolls it back, and running it again on a schema that has its tables
/// changes nothing.
/// </summary>
public sealed class ArcadeMigrationTests : IDisposable
{
    private const string LevelRow = "INSERT INTO ArcadeLevels (WorldId, Level, BestStars, BestScore, Plays, Clears, FirstClearedAt, UpdatedAt) VALUES ('meadow', 1, 3, 2600, 2, 1, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:35:00.0000000Z')";

    private const string RunRow = "INSERT INTO ArcadeRuns (Mode, WorldId, Seed, Outcome, Score, StartedAt, FinishedAt) VALUES ('Endless', NULL, 'F88G96N9MAE44', 'TimeUp', 900, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:36:00.0000000Z')";

    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task AFreshDatabase_HasTheArcadeTables_KeyedByWorldAndLevel()
    {
        await InitializeAsync();

        using SqliteConnection connection = _file.Open();
        Sql.Columns(connection, "ArcadeLevels").Should().BeEquivalentTo(
            [
                new ColumnInfo("WorldId", "TEXT", NotNull: true, null),
                new ColumnInfo("Level", "INTEGER", NotNull: true, null),
                new ColumnInfo("BestStars", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("BestScore", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("Plays", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("Clears", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("FirstClearedAt", "TEXT", NotNull: false, null),
                new ColumnInfo("UpdatedAt", "TEXT", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Rows(connection, "SELECT name FROM pragma_table_info('ArcadeLevels') WHERE pk > 0 ORDER BY pk").Should().Equal("name=WorldId", "name=Level");
        Sql.Columns(connection, "ArcadeRuns").Should().BeEquivalentTo(
            [
                new ColumnInfo("Id", "INTEGER", NotNull: false, null),
                new ColumnInfo("Mode", "TEXT", NotNull: true, null),
                new ColumnInfo("WorldId", "TEXT", NotNull: false, null),
                new ColumnInfo("Seed", "TEXT", NotNull: true, null),
                new ColumnInfo("Outcome", "TEXT", NotNull: true, null),
                new ColumnInfo("Score", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("LevelsCleared", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("LastLevel", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("WordsFound", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("LongestWord", "TEXT", NotNull: true, "''"),
                new ColumnInfo("BestComboHundredths", "INTEGER", NotNull: true, "100"),
                new ColumnInfo("Fevers", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("LettersUsed", "TEXT", NotNull: true, "''"),
                new ColumnInfo("PlaySeconds", "REAL", NotNull: true, "0"),
                new ColumnInfo("StartedAt", "TEXT", NotNull: true, null),
                new ColumnInfo("FinishedAt", "TEXT", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
        Sql.IndexColumns(connection, "IX_ArcadeRuns_Mode_Score").Should().Equal("Mode", "Score DESC");
        Sql.Rows(connection, "SELECT (SELECT COUNT(*) FROM ArcadeLevels) AS Levels, (SELECT COUNT(*) FROM ArcadeRuns) AS Runs").Should().Equal("Levels=0|Runs=0");
    }

    [Fact]
    public async Task TheTablesThemselves_RefuseASecondRowForALevel_AndImpossibleValues()
    {
        await InitializeAsync();
        _file.Execute(LevelRow);
        _file.Execute(RunRow);

        Action secondRow = () => _file.Execute("INSERT INTO ArcadeLevels (WorldId, Level, UpdatedAt) VALUES ('meadow', 1, '2026-10-21T10:00:00.0000000Z')");
        Action fourStars = () => _file.Execute("INSERT INTO ArcadeLevels (WorldId, Level, BestStars, UpdatedAt) VALUES ('meadow', 2, 4, '2026-10-21T10:00:00.0000000Z')");
        Action levelZero = () => _file.Execute("INSERT INTO ArcadeLevels (WorldId, Level, UpdatedAt) VALUES ('meadow', 0, '2026-10-21T10:00:00.0000000Z')");
        Action negativeScore = () => _file.Execute("INSERT INTO ArcadeLevels (WorldId, Level, BestScore, UpdatedAt) VALUES ('meadow', 3, -1, '2026-10-21T10:00:00.0000000Z')");
        Action otherMode = () => _file.Execute("INSERT INTO ArcadeRuns (Mode, Seed, Outcome, StartedAt, FinishedAt) VALUES ('Tournament', 'F88G96N9MAE44', 'Quit', '2026-10-21T10:00:00.0000000Z', '2026-10-21T10:01:00.0000000Z')");

        secondRow.Should().Throw<SqliteException>("the primary key is the world and the level");
        fourStars.Should().Throw<SqliteException>("a level gives 0 to 3 stars");
        levelZero.Should().Throw<SqliteException>("levels count from 1");
        negativeScore.Should().Throw<SqliteException>("a score is never negative");
        otherMode.Should().Throw<SqliteException>("a run is a Level Run or Endless");
        using SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT (SELECT COUNT(*) FROM ArcadeLevels) AS Levels, (SELECT COUNT(*) FROM ArcadeRuns) AS Runs").Should().Equal("Levels=1|Runs=1");
    }

    [Fact]
    public async Task ADatabaseAtVersion4_TakesStep5_AndKeepsEveryRow()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version4 = _file.CreateDatabase([.. all.Take(4)]))
        {
            await version4.InitializeAsync();
        }

        _file.Execute(LegacyFixtures.V157Rows);
        _file.Execute("INSERT INTO DailyResults (DailyDate, GameMode, Seed, StartedAt) VALUES ('2026-10-20', 'Standard', 'F88G96N9MAE44', '2026-10-20T18:00:00.0000000Z')");
        IReadOnlyList<string> before = ReadEarlierRows();

        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = new MigrationRunner([.. all.Take(5)], NullLogger.Instance).Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(4, 5, [5]));
        ReadEarlierRows().Should().Equal(before, "step 5 only adds tables");
        using SqliteConnection check = _file.Open();
        Sql.TableExists(check, "ArcadeLevels").Should().BeTrue();
        Sql.TableExists(check, "ArcadeRuns").Should().BeTrue();
    }

    [Fact]
    public async Task AV157Database_UpgradesWithEmptyArcadeTables_AndEveryRowPreserved()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> before = ReadV157Rows();

        await InitializeAsync();

        using SqliteConnection connection = _file.Open();
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        ReadV157Rows().Should().Equal(before, "every v1.5.7 row survives the upgrade");
        Sql.Rows(connection, "SELECT (SELECT COUNT(*) FROM ArcadeLevels) AS Levels, (SELECT COUNT(*) FROM ArcadeRuns) AS Runs").Should().Equal(["Levels=0|Runs=0"], "nobody played the Arcade before M6");
    }

    [Fact]
    public async Task Step5_WhenItFailsPartWay_IsRolledBack_AndARetryCompletesIt()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version4 = _file.CreateDatabase([.. all.Take(4)]))
        {
            await version4.InitializeAsync();
        }

        IReadOnlyList<string> schemaBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
        }

        var failing = new DelegateMigration(5, "Arcade progress, failing after its tables", (connection, transaction) =>
        {
            all[4].Apply(connection, transaction);
            throw new InvalidOperationException("Injected failure after the Arcade tables");
        });
        using SqliteConnection target = _file.Open();

        Action act = () => new MigrationRunner([.. all.Take(4), failing], NullLogger.Instance).Migrate(target);

        act.Should().Throw<DatabaseMigrationException>().Which.SchemaVersion.Should().Be(4);
        Sql.UserVersion(target).Should().Be(4, "a failed step must not record its version");
        Sql.TableExists(target, "ArcadeLevels").Should().BeFalse("the failed step's tables are rolled back");
        Sql.TableExists(target, "ArcadeRuns").Should().BeFalse();
        Sql.SchemaText(target).Should().Equal(schemaBefore);

        MigrationResult retry = new MigrationRunner([.. all.Take(5)], NullLogger.Instance).Migrate(target);

        retry.Should().BeEquivalentTo(new MigrationResult(4, 5, [5]));
        Sql.TableExists(target, "ArcadeLevels").Should().BeTrue();
    }

    [Fact]
    public async Task Step5_RunAgainOnASchemaThatHasItsTables_ChangesNothing()
    {
        await InitializeAsync();
        _file.Execute(LevelRow);
        _file.Execute(RunRow);
        IReadOnlyList<string> schemaBefore;
        IReadOnlyList<string> rowsBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
            rowsBefore = ReadArcadeRows(connection);
        }

        // Forget step 5, as a database restored from a backup taken mid-upgrade might, and run it again.
        _file.Execute("PRAGMA user_version = 4");
        using SqliteConnection again = _file.Open();

        MigrationResult result = new MigrationRunner([.. SchemaMigrations.Create(NullLogger.Instance).Take(5)], NullLogger.Instance).Migrate(again);

        result.AppliedVersions.Should().Equal(5);
        Sql.SchemaText(again).Should().Equal(schemaBefore, "re-applying step 5 to a schema that has its tables changes nothing");
        ReadArcadeRows(again).Should().Equal(rowsBefore);
    }

    private static List<string> ReadArcadeRows(SqliteConnection connection) =>
        [.. Sql.Rows(connection, "SELECT * FROM ArcadeLevels ORDER BY WorldId, Level"), .. Sql.Rows(connection, "SELECT * FROM ArcadeRuns ORDER BY Id")];

    private async Task InitializeAsync()
    {
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();
    }

    private List<string> ReadV157Rows()
    {
        using SqliteConnection connection = _file.Open();
        return [.. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query))];
    }

    private List<string> ReadEarlierRows()
    {
        using SqliteConnection connection = _file.Open();
        return [.. ReadV157Rows(), .. Sql.Rows(connection, "SELECT * FROM DailyResults ORDER BY DailyDate, GameMode")];
    }
}
