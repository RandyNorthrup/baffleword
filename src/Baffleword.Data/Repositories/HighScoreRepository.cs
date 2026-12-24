// <copyright file="HighScoreRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Data.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// SQLite-based high score repository.
/// </summary>
/// <remarks>
/// Scores are kept per high-score table (<see cref="HighScoreKey"/>: board, play style and variants),
/// at most <see cref="MaxEntriesPerTable"/> each, highest first; equal scores rank in the order they were
/// set, so a tie never passes the earlier score and tied rows show and prune the same way every time. The
/// <see cref="IHighScoreRepository"/> members work on the Tournament table of a board, which holds every
/// score recorded before play styles existed.
/// </remarks>
public sealed class HighScoreRepository : IHighScoreRepository
{
    /// <summary>
    /// The number of scores kept per high-score table; lower scores are pruned when a new one is added.
    /// </summary>
    public const int MaxEntriesPerTable = 50;

    private readonly BafflewordDatabase _database;
    private readonly ILogger<HighScoreRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="HighScoreRepository"/> class.
    /// </summary>
    /// <param name="database">The database instance.</param>
    /// <param name="logger">The logger instance.</param>
    public HighScoreRepository(BafflewordDatabase database, ILogger<HighScoreRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Records a Tournament score with no variants and no seed, the same as
    /// <see cref="AddAsync(HighScoreEntry, string, string, string)"/> with
    /// <see cref="HighScoreKey.TournamentPlayStyle"/> and <see cref="HighScoreKey.NoVariants"/>.
    /// </remarks>
    public async Task AddAsync(HighScoreEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await AddAsync(entry, HighScoreKey.TournamentPlayStyle, HighScoreKey.NoVariants, seed: null).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a high score to the table for its board, <paramref name="playStyle"/> and
    /// <paramref name="variants"/>, then prunes that table to <see cref="MaxEntriesPerTable"/> entries.
    /// Other tables are never pruned by this call.
    /// </summary>
    /// <param name="entry">
    /// The score; its <see cref="HighScoreEntry.GameMode"/> is the board. Its <see cref="HighScoreEntry.Id"/>
    /// is set to the stored row's.
    /// </param>
    /// <param name="playStyle">The play style name, such as <see cref="HighScoreKey.TournamentPlayStyle"/>.</param>
    /// <param name="variants">The canonical variants text; <see cref="HighScoreKey.NoVariants"/> for none.</param>
    /// <param name="seed">The board seed for a seeded round, or <see langword="null"/>.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task AddAsync(HighScoreEntry entry, string playStyle, string variants, string? seed)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(playStyle);
        ArgumentNullException.ThrowIfNull(variants);

        string gameMode = entry.GameMode.ToString();

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO HighScores (Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, GameMode, AchievedAt,
                                    PlayStyle, Variants, Seed)
            VALUES (@Score, @WordsFound, @LongestWord, @CompletionPercentage, @TimerDurationSeconds, @GameMode, @AchievedAt,
                    @PlayStyle, @Variants, @Seed)
            RETURNING Id
            """;

        command.Parameters.AddWithValue("@Score", entry.Score);
        command.Parameters.AddWithValue("@WordsFound", entry.WordsFound);
        command.Parameters.AddWithValue("@LongestWord", entry.LongestWord);
        command.Parameters.AddWithValue("@CompletionPercentage", entry.CompletionPercentage);
        command.Parameters.AddWithValue("@TimerDurationSeconds", (int)entry.TimerDuration.TotalSeconds);
        command.Parameters.AddWithValue("@GameMode", gameMode);
        command.Parameters.AddWithValue("@AchievedAt", entry.AchievedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@PlayStyle", playStyle);
        command.Parameters.AddWithValue("@Variants", variants);
        command.Parameters.AddWithValue("@Seed", seed is null ? DBNull.Value : seed);

        // The entry takes the id of the row it became, so a caller can find it in its table (first place compares it
        // with the leader's).
        object? id = await command.ExecuteScalarAsync().ConfigureAwait(false);
        entry.Id = Convert.ToInt32(id, CultureInfo.InvariantCulture);

        // Prune entries beyond the top 50 of this table to prevent unbounded growth. Equal scores rank by id, the
        // earlier first, as every query here reads them, so a tie prunes the later entry.
        using SqliteCommand pruneCommand = connection.CreateCommand();
        pruneCommand.CommandText = """
            DELETE FROM HighScores
            WHERE GameMode = @GameMode AND PlayStyle = @PlayStyle AND Variants = @Variants AND Id NOT IN (
                SELECT Id FROM HighScores
                WHERE GameMode = @GameMode AND PlayStyle = @PlayStyle AND Variants = @Variants
                ORDER BY Score DESC, Id ASC
                LIMIT @Keep
            )
            """;
        pruneCommand.Parameters.AddWithValue("@GameMode", gameMode);
        pruneCommand.Parameters.AddWithValue("@PlayStyle", playStyle);
        pruneCommand.Parameters.AddWithValue("@Variants", variants);
        pruneCommand.Parameters.AddWithValue("@Keep", MaxEntriesPerTable);
        int pruned = await pruneCommand.ExecuteNonQueryAsync().ConfigureAwait(false);
        if (pruned > 0 && _logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Pruned {Count} excess high score entries for {Mode} {PlayStyle}", pruned, entry.GameMode, playStyle);
        }

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("High score {Score} recorded", entry.Score);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Reads the Tournament table (no variants) of the board named <paramref name="gameMode"/>.</remarks>
    public async Task<IReadOnlyList<HighScoreEntry>> GetTopAsync(string gameMode, int count)
    {
        List<HighScoreRecord> records = await QueryTopAsync(gameMode, HighScoreKey.TournamentPlayStyle, HighScoreKey.NoVariants, count)
            .ConfigureAwait(false);
        return records.ConvertAll(record => record.Entry);
    }

    /// <summary>
    /// Gets the top scores of one high-score table, highest first.
    /// </summary>
    /// <param name="key">The table: board, play style and variants.</param>
    /// <param name="count">The maximum number of results.</param>
    /// <returns>The top scores with their setup and seed.</returns>
    public async Task<IReadOnlyList<HighScoreRecord>> GetTopAsync(HighScoreKey key, int count)
    {
        ValidateKey(key);
        return await QueryTopAsync(key.GameMode.ToString(), key.PlayStyle, key.Variants, count).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>Reads the Tournament table (no variants) of the board named <paramref name="gameMode"/>.</remarks>
    public Task<int> GetMinimumTopScoreAsync(string gameMode, int topN)
    {
        return QueryMinimumTopScoreAsync(gameMode, HighScoreKey.TournamentPlayStyle, HighScoreKey.NoVariants, topN);
    }

    /// <summary>
    /// Gets the minimum score currently in the top N of one high-score table.
    /// </summary>
    /// <param name="key">The table: board, play style and variants.</param>
    /// <param name="topN">The number of top positions to consider.</param>
    /// <returns>The minimum score in the top N, or 0 if fewer than N entries exist.</returns>
    public async Task<int> GetMinimumTopScoreAsync(HighScoreKey key, int topN)
    {
        ValidateKey(key);
        return await QueryMinimumTopScoreAsync(key.GameMode.ToString(), key.PlayStyle, key.Variants, topN).ConfigureAwait(false);
    }

    private static void ValidateKey(HighScoreKey key)
    {
        if (string.IsNullOrWhiteSpace(key.PlayStyle))
        {
            throw new ArgumentException("The high-score key needs a play style.", nameof(key));
        }

        if (key.Variants is null)
        {
            throw new ArgumentException("The high-score key needs variants text; use HighScoreKey.NoVariants for none.", nameof(key));
        }
    }

    private static HighScoreRecord ReadHighScoreRecord(SqliteDataReader reader)
    {
        string gameModeStr = reader.GetString(6);
        GameMode gameMode = Enum.TryParse<GameMode>(gameModeStr, out GameMode gm) ? gm : GameMode.Standard;

        var entry = new HighScoreEntry
        {
            Id = reader.GetInt32(0),
            Score = reader.GetInt32(1),
            WordsFound = reader.GetInt32(2),
            LongestWord = reader.GetString(3),
            CompletionPercentage = reader.GetDouble(4),
            TimerDuration = TimeSpan.FromSeconds(reader.GetInt32(5)),
            GameMode = gameMode,
            AchievedAt = DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        };

        var key = new HighScoreKey(gameMode, reader.GetString(8), reader.GetString(9));
        string? seed = reader.IsDBNull(10) ? null : reader.GetString(10);
        entry.Seed = seed;
        return new HighScoreRecord(entry, key, seed);
    }

    private async Task<List<HighScoreRecord>> QueryTopAsync(string gameMode, string playStyle, string variants, int count)
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, GameMode, AchievedAt,
                   PlayStyle, Variants, Seed
            FROM HighScores
            WHERE GameMode = @GameMode AND PlayStyle = @PlayStyle AND Variants = @Variants
            ORDER BY Score DESC, Id ASC
            LIMIT @Count
            """;

        command.Parameters.AddWithValue("@GameMode", gameMode);
        command.Parameters.AddWithValue("@PlayStyle", playStyle);
        command.Parameters.AddWithValue("@Variants", variants);
        command.Parameters.AddWithValue("@Count", count);

        var records = new List<HighScoreRecord>();
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            records.Add(ReadHighScoreRecord(reader));
        }

        return records;
    }

    private async Task<int> QueryMinimumTopScoreAsync(string gameMode, string playStyle, string variants, int topN)
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT CASE
                WHEN COUNT(*) < @TopN THEN 0
                ELSE COALESCE(MIN(Score), 0)
            END
            FROM (
                SELECT Score FROM HighScores
                WHERE GameMode = @GameMode AND PlayStyle = @PlayStyle AND Variants = @Variants
                ORDER BY Score DESC, Id ASC
                LIMIT @TopN
            )
            """;

        command.Parameters.AddWithValue("@GameMode", gameMode);
        command.Parameters.AddWithValue("@PlayStyle", playStyle);
        command.Parameters.AddWithValue("@Variants", variants);
        command.Parameters.AddWithValue("@TopN", topN);

        object? result = await command.ExecuteScalarAsync().ConfigureAwait(false);
        return result is long score ? (int)score : 0;
    }
}
