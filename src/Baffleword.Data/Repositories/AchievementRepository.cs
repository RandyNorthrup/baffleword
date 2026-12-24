// <copyright file="AchievementRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Data.Models;
using Microsoft.Data.Sqlite;

/// <summary>
/// SQLite-based achievement repository.
/// </summary>
/// <remarks>
/// Besides the <see cref="IAchievementRepository"/> members, it reads and writes each achievement's
/// string <c>Key</c> and the persisted progress counters in <c>AchievementProgress</c>.
/// </remarks>
public sealed class AchievementRepository : IAchievementRepository
{
    private readonly BafflewordDatabase _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementRepository"/> class.
    /// </summary>
    /// <param name="database">The database instance.</param>
    public AchievementRepository(BafflewordDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Achievement>> GetAllAsync()
    {
        IReadOnlyList<AchievementRecord> records = await GetAllWithKeysAsync().ConfigureAwait(false);
        return [.. records.Select(record => record.Achievement)];
    }

    /// <summary>
    /// Gets every achievement row with its string key, ordered by numeric ID.
    /// </summary>
    /// <returns>All achievement rows.</returns>
    public async Task<IReadOnlyList<AchievementRecord>> GetAllWithKeysAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Description, IsUnlocked, UnlockedAt, Key FROM Achievements ORDER BY Id";

        var records = new List<AchievementRecord>();
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            bool isUnlockedAtNull = await reader.IsDBNullAsync(4).ConfigureAwait(false);
            bool isKeyNull = await reader.IsDBNullAsync(5).ConfigureAwait(false);
            var achievement = new Achievement
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Description = reader.GetString(2),
                IsUnlocked = reader.GetInt32(3) != 0,
                UnlockedAt = isUnlockedAtNull
                    ? null
                    : DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            };
            records.Add(new AchievementRecord(achievement, isKeyNull ? null : reader.GetString(5)));
        }

        return records;
    }

    /// <inheritdoc/>
    /// <remarks>Inserts or updates the row by ID. A <c>Key</c> already stored on the row is kept.</remarks>
    public async Task SaveAsync(Achievement achievement)
    {
        ArgumentNullException.ThrowIfNull(achievement);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Achievements (Id, Name, Description, IsUnlocked, UnlockedAt)
            VALUES (@Id, @Name, @Description, @IsUnlocked, @UnlockedAt)
            ON CONFLICT(Id) DO UPDATE SET
                Name = excluded.Name,
                Description = excluded.Description,
                IsUnlocked = excluded.IsUnlocked,
                UnlockedAt = excluded.UnlockedAt
            """;

        AddAchievementParameters(command, achievement);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Inserts or updates an achievement row by ID, including its string key.
    /// </summary>
    /// <param name="achievement">The achievement to save.</param>
    /// <param name="key">The string ID to store, or <see langword="null"/> to clear it.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task SaveAsync(Achievement achievement, string? key)
    {
        ArgumentNullException.ThrowIfNull(achievement);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Achievements (Id, Name, Description, IsUnlocked, UnlockedAt, Key)
            VALUES (@Id, @Name, @Description, @IsUnlocked, @UnlockedAt, @Key)
            ON CONFLICT(Id) DO UPDATE SET
                Name = excluded.Name,
                Description = excluded.Description,
                IsUnlocked = excluded.IsUnlocked,
                UnlockedAt = excluded.UnlockedAt,
                Key = excluded.Key
            """;

        AddAchievementParameters(command, achievement);
        command.Parameters.AddWithValue("@Key", key is null ? DBNull.Value : key);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Gets every persisted progress counter, ordered by ID.
    /// </summary>
    /// <returns>All progress counters.</returns>
    public async Task<IReadOnlyList<AchievementProgressRecord>> GetAllProgressAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Counter, UpdatedAt FROM AchievementProgress ORDER BY Id";

        var records = new List<AchievementProgressRecord>();
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            records.Add(await ReadProgressAsync(reader).ConfigureAwait(false));
        }

        return records;
    }

    /// <summary>
    /// Gets one progress counter.
    /// </summary>
    /// <param name="id">The counter ID.</param>
    /// <returns>The counter, or <see langword="null"/> if it has never been written.</returns>
    public async Task<AchievementProgressRecord?> GetProgressAsync(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Counter, UpdatedAt FROM AchievementProgress WHERE Id = @Id";
        command.Parameters.AddWithValue("@Id", id);

        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        return await reader.ReadAsync().ConfigureAwait(false)
            ? await ReadProgressAsync(reader).ConfigureAwait(false)
            : null;
    }

    /// <summary>
    /// Sets a progress counter to an exact value, creating it if needed.
    /// </summary>
    /// <param name="id">The counter ID.</param>
    /// <param name="counter">The new value; zero or more.</param>
    /// <param name="updatedAt">When the change happened.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task SetProgressAsync(string id, long counter, DateTime updatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegative(counter);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AchievementProgress (Id, Counter, UpdatedAt)
            VALUES (@Id, @Counter, @UpdatedAt)
            ON CONFLICT(Id) DO UPDATE SET
                Counter = excluded.Counter,
                UpdatedAt = excluded.UpdatedAt
            """;
        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue("@Counter", counter);
        command.Parameters.AddWithValue("@UpdatedAt", updatedAt.ToString("O", CultureInfo.InvariantCulture));

        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Adds to a progress counter in one atomic statement, creating it at <paramref name="amount"/> if needed.
    /// </summary>
    /// <param name="id">The counter ID.</param>
    /// <param name="amount">The amount to add; zero or more.</param>
    /// <param name="updatedAt">When the change happened.</param>
    /// <returns>The counter's value after the change.</returns>
    public async Task<long> IncrementProgressAsync(string id, long amount, DateTime updatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AchievementProgress (Id, Counter, UpdatedAt)
            VALUES (@Id, @Amount, @UpdatedAt)
            ON CONFLICT(Id) DO UPDATE SET
                Counter = Counter + excluded.Counter,
                UpdatedAt = excluded.UpdatedAt
            RETURNING Counter
            """;
        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue("@Amount", amount);
        command.Parameters.AddWithValue("@UpdatedAt", updatedAt.ToString("O", CultureInfo.InvariantCulture));

        object? result = await command.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static void AddAchievementParameters(SqliteCommand command, Achievement achievement)
    {
        command.Parameters.AddWithValue("@Id", achievement.Id);
        command.Parameters.AddWithValue("@Name", achievement.Name);
        command.Parameters.AddWithValue("@Description", achievement.Description);
        command.Parameters.AddWithValue("@IsUnlocked", achievement.IsUnlocked ? 1 : 0);
        object unlockedAtValue = achievement.UnlockedAt.HasValue
            ? achievement.UnlockedAt.Value.ToString("O", CultureInfo.InvariantCulture)
            : (object)DBNull.Value;
        command.Parameters.AddWithValue("@UnlockedAt", unlockedAtValue);
    }

    private static async Task<AchievementProgressRecord> ReadProgressAsync(SqliteDataReader reader)
    {
        bool isUpdatedAtNull = await reader.IsDBNullAsync(2).ConfigureAwait(false);
        DateTime? updatedAt = isUpdatedAtNull
            ? null
            : DateTime.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return new AchievementProgressRecord(reader.GetString(0), reader.GetInt64(1), updatedAt);
    }
}
