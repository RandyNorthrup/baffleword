// <copyright file="ArcadeIntroCardRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>
/// Remembers the Arcade's intro cards the player has seen, in schema version 7: one <c>ArcadeIntroCards</c> row per card.
/// Seeing a card again keeps its first time.
/// </summary>
public sealed class ArcadeIntroCardRepository : IIntroCardStore
{
    private const string RoundTripFormat = "O";

    private const string LoadSql = "SELECT CardId FROM ArcadeIntroCards ORDER BY CardId";

    private const string MarkSql = "INSERT INTO ArcadeIntroCards (CardId, SeenAt) VALUES (@CardId, @SeenAt) ON CONFLICT(CardId) DO NOTHING";

    private const string ResetSql = "DELETE FROM ArcadeIntroCards";

    private readonly BafflewordDatabase _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeIntroCardRepository"/> class.
    /// </summary>
    /// <param name="database">The database.</param>
    public ArcadeIntroCardRepository(BafflewordDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    /// <inheritdoc/>
    public Task<IReadOnlySet<string>> LoadSeenAsync() => ReadIdsAsync(discoveries: false);

    /// <inheritdoc/>
    public Task<IReadOnlySet<string>> LoadDiscoveriesAsync() => ReadIdsAsync(discoveries: true);

    /// <inheritdoc/>
    public async Task MarkSeenAsync(string cardId, DateTime seenAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = MarkSql;
        command.Parameters.AddWithValue("@CardId", cardId);
        command.Parameters.AddWithValue("@SeenAt", DateTime.SpecifyKind(seenAtUtc, DateTimeKind.Utc).ToString(RoundTripFormat, CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ResetAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = ResetSql;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private async Task<IReadOnlySet<string>> ReadIdsAsync(bool discoveries)
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        if (discoveries)
        {
            command.CommandText = "SELECT CardId FROM ArcadeJournal ORDER BY CardId";
        }
        else
        {
            command.CommandText = LoadSql;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            seen.Add(reader.GetString(0));
        }

        return seen;
    }
}
