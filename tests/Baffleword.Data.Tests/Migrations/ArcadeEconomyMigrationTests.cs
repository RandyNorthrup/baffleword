// <copyright file="ArcadeEconomyMigrationTests.cs" company="Randy Northrup">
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
/// Schema version 6 adds the Arcade's economy: the coin wallet (one row, coins never below zero) and the
/// consumable bank (one row per consumable), created in one transaction with every earlier row, Arcade progress
/// included, left exactly as it was. A failure part way rolls it back, and running it again changes nothing.
/// </summary>
public sealed class ArcadeEconomyMigrationTests : IDisposable
{
    private const string WalletRow = "INSERT INTO ArcadeWallet (Id, Coins, TotalEarned, TotalSpent, Loadout, UpdatedAt) VALUES (1, 140, 200, 60, 'slow-mo,,hint', '2026-10-23T09:30:00.0000000Z')";

    private const string BankRow = "INSERT INTO ArcadeBank (ConsumableId, Count) VALUES ('slow-mo', 2)";

    private const string LevelRow = "INSERT INTO ArcadeLevels (WorldId, Level, BestStars, BestScore, Plays, Clears, FirstClearedAt, UpdatedAt) VALUES ('meadow', 1, 3, 2600, 2, 1, '2026-10-21T09:30:00.0000000Z', '2026-10-21T09:35:00.0000000Z')";

    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task AFreshDatabase_HasTheWalletAndTheBank_Empty()
    {
        await InitializeAsync();

        using SqliteConnection connection = _file.Open();
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        Sql.Columns(connection, "ArcadeWallet").Should().BeEquivalentTo(
            [
                new ColumnInfo("Id", "INTEGER", NotNull: false, null),
                new ColumnInfo("Coins", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("TotalEarned", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("TotalSpent", "INTEGER", NotNull: true, "0"),
                new ColumnInfo("Loadout", "TEXT", NotNull: true, "''"),
                new ColumnInfo("UpdatedAt", "TEXT", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Columns(connection, "ArcadeBank").Should().BeEquivalentTo(
            [
                new ColumnInfo("ConsumableId", "TEXT", NotNull: true, null),
                new ColumnInfo("Count", "INTEGER", NotNull: true, null),
            ],
            options => options.WithStrictOrdering());
        Sql.Rows(connection, "SELECT (SELECT COUNT(*) FROM ArcadeWallet) AS Wallets, (SELECT COUNT(*) FROM ArcadeBank) AS Stacks").Should().Equal("Wallets=0|Stacks=0");
    }

    [Fact]
    public async Task TheTablesThemselves_RefuseASecondWallet_NegativeCoins_AndASecondStack()
    {
        await InitializeAsync();
        _file.Execute(WalletRow);
        _file.Execute(BankRow);

        Action secondWallet = () => _file.Execute("INSERT INTO ArcadeWallet (Id, Coins, UpdatedAt) VALUES (2, 5, '2026-10-23T10:00:00.0000000Z')");
        Action negativeCoins = () => _file.Execute("UPDATE ArcadeWallet SET Coins = -1 WHERE Id = 1");
        Action negativeSpent = () => _file.Execute("UPDATE ArcadeWallet SET TotalSpent = -1 WHERE Id = 1");
        Action secondStack = () => _file.Execute("INSERT INTO ArcadeBank (ConsumableId, Count) VALUES ('slow-mo', 1)");
        Action negativeCount = () => _file.Execute("INSERT INTO ArcadeBank (ConsumableId, Count) VALUES ('hint', -1)");

        secondWallet.Should().Throw<SqliteException>("the wallet is a single row");
        negativeCoins.Should().Throw<SqliteException>("the coins never go below zero");
        negativeSpent.Should().Throw<SqliteException>("the totals never go below zero");
        secondStack.Should().Throw<SqliteException>("a consumable has one stack");
        negativeCount.Should().Throw<SqliteException>("a stack never goes below zero");
        using SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT Coins, Loadout FROM ArcadeWallet").Should().Equal("Coins=140|Loadout=slow-mo,,hint");
    }

    [Fact]
    public async Task ADatabaseAtVersion5_TakesStep6_AndKeepsEveryRow_ArcadeProgressIncluded()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version5 = _file.CreateDatabase([.. all.Take(5)]))
        {
            await version5.InitializeAsync();
        }

        _file.Execute(LegacyFixtures.V157Rows);
        _file.Execute(LevelRow);
        IReadOnlyList<string> before = ReadEarlierRows();

        MigrationResult result;
        using (SqliteConnection connection = _file.Open())
        {
            result = new MigrationRunner([.. all.Take(6)], NullLogger.Instance).Migrate(connection);
        }

        result.Should().BeEquivalentTo(new MigrationResult(5, 6, [6]));
        ReadEarlierRows().Should().Equal(before, "step 6 only adds tables");
        using SqliteConnection check = _file.Open();
        Sql.TableExists(check, "ArcadeWallet").Should().BeTrue();
        Sql.TableExists(check, "ArcadeBank").Should().BeTrue();
    }

    [Fact]
    public async Task AV157Database_UpgradesToVersion6_WithNoWalletYet()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);

        await InitializeAsync();

        using SqliteConnection connection = _file.Open();
        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        Sql.Rows(connection, "SELECT (SELECT COUNT(*) FROM ArcadeWallet) AS Wallets, (SELECT COUNT(*) FROM ArcadeBank) AS Stacks").Should().Equal(["Wallets=0|Stacks=0"], "a new wallet is made with the starting coins on first use");
    }

    [Fact]
    public async Task Step6_WhenItFailsPartWay_IsRolledBack_AndARetryCompletesIt()
    {
        IReadOnlyList<IMigration> all = SchemaMigrations.Create(NullLogger.Instance);
        using (BafflewordDatabase version5 = _file.CreateDatabase([.. all.Take(5)]))
        {
            await version5.InitializeAsync();
        }

        IReadOnlyList<string> schemaBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
        }

        var failing = new DelegateMigration(6, "Arcade economy, failing after its tables", (connection, transaction) =>
        {
            all[5].Apply(connection, transaction);
            throw new InvalidOperationException("Injected failure after the economy tables");
        });
        using SqliteConnection target = _file.Open();

        Action act = () => new MigrationRunner([.. all.Take(5), failing], NullLogger.Instance).Migrate(target);

        act.Should().Throw<DatabaseMigrationException>().Which.SchemaVersion.Should().Be(5);
        Sql.UserVersion(target).Should().Be(5, "a failed step must not record its version");
        Sql.TableExists(target, "ArcadeWallet").Should().BeFalse("the failed step's tables are rolled back");
        Sql.TableExists(target, "ArcadeBank").Should().BeFalse();
        Sql.SchemaText(target).Should().Equal(schemaBefore);

        MigrationResult retry = new MigrationRunner([.. all.Take(6)], NullLogger.Instance).Migrate(target);

        retry.Should().BeEquivalentTo(new MigrationResult(5, 6, [6]));
        Sql.TableExists(target, "ArcadeWallet").Should().BeTrue();
    }

    [Fact]
    public async Task Step6_RunAgainOnASchemaThatHasItsTables_ChangesNothing()
    {
        await InitializeAsync();
        _file.Execute(WalletRow);
        _file.Execute(BankRow);
        IReadOnlyList<string> schemaBefore;
        IReadOnlyList<string> rowsBefore;
        using (SqliteConnection connection = _file.Open())
        {
            schemaBefore = Sql.SchemaText(connection);
            rowsBefore = ReadEconomyRows(connection);
        }

        _file.Execute("PRAGMA user_version = 5");
        using SqliteConnection again = _file.Open();

        MigrationResult result = new MigrationRunner([.. SchemaMigrations.Create(NullLogger.Instance).Take(6)], NullLogger.Instance).Migrate(again);

        result.AppliedVersions.Should().Equal(6);
        Sql.SchemaText(again).Should().Equal(schemaBefore, "re-applying step 6 to a schema that has its tables changes nothing");
        ReadEconomyRows(again).Should().Equal(rowsBefore);
    }

    private static List<string> ReadEconomyRows(SqliteConnection connection) =>
        [.. Sql.Rows(connection, "SELECT * FROM ArcadeWallet"), .. Sql.Rows(connection, "SELECT * FROM ArcadeBank ORDER BY ConsumableId")];

    private async Task InitializeAsync()
    {
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();
    }

    private List<string> ReadEarlierRows()
    {
        using SqliteConnection connection = _file.Open();
        return [.. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query)), .. Sql.Rows(connection, "SELECT * FROM ArcadeLevels ORDER BY WorldId, Level")];
    }
}
