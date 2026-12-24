// <copyright file="ArcadeEconomyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// Saves the Arcade's economy in schema version 6: the wallet's single row (coins, totals, the last loadout) and one
/// bank row per consumable held. A save replaces both in one transaction; bank rows that can't be read are skipped with
/// a warning.
/// </summary>
public sealed class ArcadeEconomyRepository : IArcadeEconomyRepository
{
    /// <summary>The separator between the loadout's slots (consumable ids never contain it).</summary>
    public const char LoadoutSeparator = ',';

    private const string RoundTripFormat = "O";

    private const string WalletSql = "SELECT Coins, TotalEarned, TotalSpent, Loadout FROM ArcadeWallet WHERE Id = 1";

    private const string BankSql = "SELECT ConsumableId, Count FROM ArcadeBank ORDER BY ConsumableId";

    private const string SaveWalletSql = """
        INSERT INTO ArcadeWallet (Id, Coins, TotalEarned, TotalSpent, Loadout, UpdatedAt)
        VALUES (1, @Coins, @TotalEarned, @TotalSpent, @Loadout, @UpdatedAt)
        ON CONFLICT(Id) DO UPDATE SET
            Coins = excluded.Coins,
            TotalEarned = excluded.TotalEarned,
            TotalSpent = excluded.TotalSpent,
            Loadout = excluded.Loadout,
            UpdatedAt = excluded.UpdatedAt
        """;

    private const string ClearBankSql = "DELETE FROM ArcadeBank";

    private const string SaveBankSql = "INSERT INTO ArcadeBank (ConsumableId, Count) VALUES (@Id, @Count)";

    private readonly BafflewordDatabase _database;
    private readonly ILogger<ArcadeEconomyRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeEconomyRepository"/> class.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="logger">The logger unreadable rows are reported to.</param>
    public ArcadeEconomyRepository(BafflewordDatabase database, ILogger<ArcadeEconomyRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<ArcadeEconomyState?> LoadAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        int coins;
        long earned;
        long spent;
        string loadout;
        using (SqliteCommand wallet = connection.CreateCommand())
        {
            wallet.CommandText = WalletSql;
            using SqliteDataReader reader = await wallet.ExecuteReaderAsync().ConfigureAwait(false);
            if (!await reader.ReadAsync().ConfigureAwait(false))
            {
                return null;
            }

            coins = reader.GetInt32(0);
            earned = reader.GetInt64(1);
            spent = reader.GetInt64(2);
            loadout = reader.GetString(3);
        }

        var bank = new Dictionary<string, int>(StringComparer.Ordinal);
        using (SqliteCommand rows = connection.CreateCommand())
        {
            rows.CommandText = BankSql;
            using SqliteDataReader reader = await rows.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                string id = reader.GetString(0);
                int count = reader.GetInt32(1);
                if (string.IsNullOrWhiteSpace(id) || id.Contains(LoadoutSeparator, StringComparison.Ordinal))
                {
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning("Skipping an unreadable Arcade bank row: '{Id}' x{Count}", id, count);
                    }

                    continue;
                }

                if (count > 0)
                {
                    bank[id] = count;
                }
            }
        }

        return new ArcadeEconomyState
        {
            Coins = coins,
            TotalEarned = earned,
            TotalSpent = spent,
            Bank = bank,
            Loadout = ReadLoadout(loadout),
        };
    }

    /// <inheritdoc/>
    public async Task SaveAsync(ArcadeEconomyState state, DateTime savedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentOutOfRangeException.ThrowIfNegative(state.Coins);
        ArgumentOutOfRangeException.ThrowIfNegative(state.TotalEarned);
        ArgumentOutOfRangeException.ThrowIfNegative(state.TotalSpent);
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        using (SqliteCommand wallet = connection.CreateCommand())
        {
            wallet.Transaction = transaction;
            wallet.CommandText = SaveWalletSql;
            wallet.Parameters.AddWithValue("@Coins", state.Coins);
            wallet.Parameters.AddWithValue("@TotalEarned", state.TotalEarned);
            wallet.Parameters.AddWithValue("@TotalSpent", state.TotalSpent);
            wallet.Parameters.AddWithValue("@Loadout", WriteLoadout(state.Loadout));
            wallet.Parameters.AddWithValue("@UpdatedAt", DateTime.SpecifyKind(savedAtUtc, DateTimeKind.Utc).ToString(RoundTripFormat, CultureInfo.InvariantCulture));
            await wallet.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        using (SqliteCommand clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = ClearBankSql;
            await clear.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        foreach ((string id, int count) in state.Bank.Where(pair => pair.Value > 0).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            using SqliteCommand row = connection.CreateCommand();
            row.Transaction = transaction;
            row.CommandText = SaveBankSql;
            row.Parameters.AddWithValue("@Id", id);
            row.Parameters.AddWithValue("@Count", count);
            await row.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        await transaction.CommitAsync().ConfigureAwait(false);
    }

    private static string WriteLoadout(IReadOnlyList<string?> loadout)
    {
        if (loadout.Any(id => id is not null && id.Contains(LoadoutSeparator, StringComparison.Ordinal)))
        {
            throw new ArgumentException("A consumable id can't contain the loadout separator.", nameof(loadout));
        }

        return string.Join(LoadoutSeparator, loadout.Select(id => id ?? string.Empty));
    }

    private static string?[] ReadLoadout(string text) =>
        text.Length == 0 ? [] : [.. text.Split(LoadoutSeparator).Select(id => id.Length == 0 ? null : id)];
}
