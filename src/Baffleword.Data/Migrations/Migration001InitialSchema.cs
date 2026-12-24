// <copyright file="Migration001InitialSchema.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// Schema version 1: the schema Baffleword shipped through v1.5.7, before schema versioning.
/// </summary>
/// <remarks>
/// It runs on three kinds of database, all reporting <c>user_version</c> 0: a new empty file; a
/// v1.5.x database that already has every table (every statement is a no-op there); and a database
/// from before v1.5, which lacks <c>HighScores.GameMode</c> and indexes scores by timer duration.
/// This step folds in the one-off GameMode column check that <see cref="BafflewordDatabase"/> used to
/// run on every start.
/// </remarks>
public sealed class Migration001InitialSchema : IMigration
{
    private const string HighScoresTable = "HighScores";
    private const string GameModeColumn = "GameMode";
    private const string ScoreIndex = "IX_HighScores_Score";

    private const string CreateTablesSql = """
        CREATE TABLE IF NOT EXISTS HighScores (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Score INTEGER NOT NULL,
            WordsFound INTEGER NOT NULL,
            LongestWord TEXT NOT NULL DEFAULT '',
            CompletionPercentage REAL NOT NULL DEFAULT 0,
            TimerDurationSeconds INTEGER NOT NULL,
            GameMode TEXT NOT NULL DEFAULT 'Standard',
            AchievedAt TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Achievements (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL,
            Description TEXT NOT NULL,
            IsUnlocked INTEGER NOT NULL DEFAULT 0,
            UnlockedAt TEXT
        );

        CREATE TABLE IF NOT EXISTS Settings (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Statistics (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );
        """;

    private const string AddGameModeSql = "ALTER TABLE HighScores ADD COLUMN GameMode TEXT NOT NULL DEFAULT 'Standard'";

    private const string DropScoreIndexSql = "DROP INDEX IX_HighScores_Score";

    private const string CreateScoreIndexSql = "CREATE INDEX IF NOT EXISTS IX_HighScores_Score ON HighScores(GameMode, Score DESC)";

    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="Migration001InitialSchema"/> class.
    /// </summary>
    /// <param name="logger">The logger that records the legacy repairs this step makes.</param>
    public Migration001InitialSchema(ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public int Version => 1;

    /// <inheritdoc/>
    public string Description => "Initial schema: high scores, achievements, settings and statistics";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        SqliteSchema.Execute(connection, transaction, CreateTablesSql);

        // Databases from before v1.5 have no GameMode column. Add it before creating the index that uses it.
        if (!SqliteSchema.ColumnExists(connection, transaction, HighScoresTable, GameModeColumn))
        {
            SqliteSchema.Execute(connection, transaction, AddGameModeSql);
            _logger.LogInformation("Migration 1: added the HighScores.GameMode column; existing scores default to Standard");
        }

        // Those databases also carry an IX_HighScores_Score on (TimerDurationSeconds, Score DESC), which
        // CREATE INDEX IF NOT EXISTS would keep. Rebuild it on (GameMode, Score DESC). An index holds no data.
        string? leadingColumn = SqliteSchema.IndexLeadingColumn(connection, transaction, ScoreIndex);
        if (leadingColumn is not null && !string.Equals(leadingColumn, GameModeColumn, StringComparison.OrdinalIgnoreCase))
        {
            SqliteSchema.Execute(connection, transaction, DropScoreIndexSql);
            _logger.LogInformation("Migration 1: rebuilt IX_HighScores_Score on (GameMode, Score DESC)");
        }

        SqliteSchema.Execute(connection, transaction, CreateScoreIndexSql);
    }
}
