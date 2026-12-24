// <copyright file="ArcadeIntroMigrationTests.cs" company="Randy Northrup">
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
/// Persistence: schema step 7 adds <c>ArcadeIntroCards</c>, forward only, on real SQLite files: a fresh
/// database has it empty; a version-6 database takes step 7 and keeps every earlier row (the Arcade's progress and
/// economy included); the table refuses an empty card id; and the step run again on a schema that has its table changes
/// nothing.
/// </summary>
public sealed class ArcadeIntroMigrationTests : IDisposable
{
    private const string LevelRow = "INSERT INTO ArcadeLevels (WorldId, Level, BestStars, BestScore, Plays, Clears, FirstClearedAt, UpdatedAt) VALUES ('meadow', 1, 3, 2600, 2, 1, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:35:00.0000000Z')";

    private const string WalletRow = "INSERT INTO ArcadeWallet (Id, Coins, TotalEarned, TotalSpent, Loadout, UpdatedAt) VALUES (1, 140, 200, 60, 'slow-mo,,hint', '2026-10-23T09:30:00.0000000Z')";

    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task AFreshDatabase_HasTheIntroCardsTable_Empty()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        using SqliteConnection connection = _file.Open();
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        Sql.Columns(connection, "ArcadeIntroCards").Should().BeEquivalentTo(
            [
                new ColumnInfo("CardId", "TEXT", NotNull: true, null),
                new ColumnInfo("SeenAt", "TEXT", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Rows(connection, "SELECT COUNT(*) AS Seen FROM ArcadeIntroCards").Should().Equal("Seen=0");
    }

    [Fact]
    public async Task ADatabaseAtVersion6_TakesStep7_AndKeepsEveryRow()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version6 = _file.CreateDatabase([.. all.Take(6)]))
        {
            await version6.InitializeAsync();
        }

        _file.Execute(LegacyFixtures.V157Rows);
        _file.Execute(LevelRow);
        _file.Execute(WalletRow);
        IReadOnlyList<string> before = ReadEarlierRows();

        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = new MigrationRunner([.. all.Take(7)], NullLogger.Instance).Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(6, 7, [7]));
        ReadEarlierRows().Should().Equal(before, "step 7 only adds a table");
        using SqliteConnection check = _file.Open();
        Sql.TableExists(check, "ArcadeIntroCards").Should().BeTrue();
    }

    [Fact]
    public async Task TheTable_RefusesAnEmptyCardId_AndASecondRowForACard()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        _file.Execute("INSERT INTO ArcadeIntroCards (CardId, SeenAt) VALUES ('frozen', '2026-11-14T09:30:00.0000000Z')");

        Action empty = () => _file.Execute("INSERT INTO ArcadeIntroCards (CardId, SeenAt) VALUES ('', '2026-11-14T09:30:00.0000000Z')");
        Action twice = () => _file.Execute("INSERT INTO ArcadeIntroCards (CardId, SeenAt) VALUES ('frozen', '2026-11-14T10:30:00.0000000Z')");

        empty.Should().Throw<SqliteException>("a card has an id");
        twice.Should().Throw<SqliteException>("a card is seen once");
    }

    [Fact]
    public async Task Step7_RunAgainOnASchemaThatHasItsTable_ChangesNothing()
    {
        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        _file.Execute("INSERT INTO ArcadeIntroCards (CardId, SeenAt) VALUES ('vine', '2026-11-14T09:30:00.0000000Z')");
        IReadOnlyList<string> schemaBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
        }

        _file.Execute("PRAGMA user_version = 6");
        using SqliteConnection again = _file.Open();

        MigrationResult result = new MigrationRunner([.. SchemaMigrations.Create(NullLogger.Instance)], NullLogger.Instance).Migrate(again);

        result.AppliedVersions.Should().Equal(7, 8, 9, 10, 11, 12, 13);
        Sql.SchemaText(again).Should().Equal(schemaBefore);
        Sql.Rows(again, "SELECT CardId FROM ArcadeIntroCards").Should().Equal("CardId=vine");
    }

    private List<string> ReadEarlierRows()
    {
        using SqliteConnection connection = _file.Open();
        return
        [
            .. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query)),
            .. Sql.Rows(connection, "SELECT * FROM ArcadeLevels ORDER BY WorldId, Level"),
            .. Sql.Rows(connection, "SELECT * FROM ArcadeWallet"),
        ];
    }
}
