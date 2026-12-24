// <copyright file="StatisticsRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Data.Sqlite;

/// <summary>
/// SQLite-based statistics repository. Each row is one statistic of one setup scope: (PlayStyle, GameMode, Variants,
/// Key) is the key and Value the stored text (schema version 3).
/// </summary>
public sealed class StatisticsRepository : IStatisticsRepository
{
    private const string SelectAllSql = "SELECT PlayStyle, GameMode, Variants, Key, Value FROM Statistics ORDER BY PlayStyle, GameMode, Variants, Key";

    private const string SelectScopeSql = """
        SELECT Key, Value FROM Statistics
        WHERE PlayStyle = @PlayStyle AND GameMode = @GameMode AND Variants = @Variants
        """;

    private const string UpsertSql = """
        INSERT OR REPLACE INTO Statistics (PlayStyle, GameMode, Variants, Key, Value)
        VALUES (@PlayStyle, @GameMode, @Variants, @Key, @Value)
        """;

    private readonly BafflewordDatabase _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatisticsRepository"/> class.
    /// </summary>
    /// <param name="database">The database instance.</param>
    public StatisticsRepository(BafflewordDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StatisticRecord>> GetAllAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = SelectAllSql;

        List<StatisticRecord> records = [];
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var scope = new StatisticsScope(reader.GetString(0), reader.GetString(1), reader.GetString(2));
            records.Add(new StatisticRecord(scope, reader.GetString(3), reader.GetString(4)));
        }

        return records;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(StatisticsScope scope)
    {
        ValidateScope(scope);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = SelectScopeSql;
        AddScope(command, scope);

        Dictionary<string, string> values = new(StringComparer.Ordinal);
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            values[reader.GetString(0)] = reader.GetString(1);
        }

        return values;
    }

    /// <inheritdoc/>
    public async Task SetAsync(StatisticsScope scope, IReadOnlyDictionary<string, string> values)
    {
        ValidateScope(scope);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Any(value => string.IsNullOrWhiteSpace(value.Key) || value.Value is null))
        {
            throw new ArgumentException("Every statistic needs a key and a value.", nameof(values));
        }

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        foreach (KeyValuePair<string, string> value in values)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = UpsertSql;
            AddScope(command, scope);
            command.Parameters.AddWithValue("@Key", value.Key);
            command.Parameters.AddWithValue("@Value", value.Value);
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        await transaction.CommitAsync().ConfigureAwait(false);
    }

    private static void ValidateScope(StatisticsScope scope)
    {
        if (string.IsNullOrWhiteSpace(scope.PlayStyleKey) || scope.BoardKey is null || scope.VariantsKey is null)
        {
            throw new ArgumentException("A statistics scope needs a play style, a board key and a variants key.", nameof(scope));
        }
    }

    private static void AddScope(SqliteCommand command, StatisticsScope scope)
    {
        command.Parameters.AddWithValue("@PlayStyle", scope.PlayStyleKey);
        command.Parameters.AddWithValue("@GameMode", scope.BoardKey);
        command.Parameters.AddWithValue("@Variants", scope.VariantsKey);
    }
}
