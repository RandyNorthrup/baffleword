// <copyright file="ArcadeProgressRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// SQLite Arcade progress (<c>ArcadeLevels</c>, one row per level played, and <c>ArcadeRuns</c>, one row per finished
/// run), from schema version 5.
/// </summary>
/// <remarks>
/// Saving a level is one upsert: a new level gets its first row; a level played again keeps the better of its stars and
/// score, counts the play (and the clear) and keeps the time of its first clear. A row that can't be read (a damaged or
/// hand-edited database) is skipped with a warning instead of failing the Arcade screens, and left out of the bests.
/// </remarks>
public sealed class ArcadeProgressRepository : IArcadeProgressRepository
{
    private const string RoundTripFormat = "O";

    private const string LevelColumns = "WorldId, Level, BestStars, BestScore, Plays, Clears, FirstClearedAt";

    private const string RecordLevelSql = """
        INSERT INTO ArcadeLevels (WorldId, Level, BestStars, BestScore, Plays, Clears, FirstClearedAt, UpdatedAt)
        VALUES (@WorldId, @Level, @Stars, @Score, 1, @Cleared, @ClearedAt, @UpdatedAt)
        ON CONFLICT(WorldId, Level) DO UPDATE SET
            BestStars = MAX(BestStars, excluded.BestStars),
            BestScore = MAX(BestScore, excluded.BestScore),
            Plays = Plays + 1,
            Clears = Clears + excluded.Clears,
            FirstClearedAt = COALESCE(FirstClearedAt, excluded.FirstClearedAt),
            UpdatedAt = excluded.UpdatedAt
        """;

    private const string LevelSql = "SELECT " + LevelColumns + " FROM ArcadeLevels WHERE WorldId = @WorldId AND Level = @Level";

    private const string LevelsSql = "SELECT " + LevelColumns + " FROM ArcadeLevels ORDER BY WorldId, Level";

    private const string RunColumns = "Mode, WorldId, Seed, Outcome, Score, LevelsCleared, LastLevel, WordsFound, LongestWord, BestComboHundredths, Fevers, LettersUsed, PlaySeconds, StartedAt, FinishedAt";

    private const string RecordRunSql = "INSERT INTO ArcadeRuns (" + RunColumns + """
        )
        VALUES (@Mode, @WorldId, @Seed, @Outcome, @Score, @LevelsCleared, @LastLevel, @WordsFound, @LongestWord, @BestCombo, @Fevers, @LettersUsed, @PlaySeconds, @StartedAt, @FinishedAt)
        """;

    private const string TopRunsSql = "SELECT " + RunColumns + """
         FROM ArcadeRuns
        WHERE Mode = @Mode
        ORDER BY Score DESC, FinishedAt ASC, Id ASC
        LIMIT @Count
        """;

    private const string AllRunsSql = "SELECT " + RunColumns + " FROM ArcadeRuns";

    private readonly BafflewordDatabase _database;
    private readonly ILogger<ArcadeProgressRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeProgressRepository"/> class.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="logger">The logger instance.</param>
    public ArcadeProgressRepository(BafflewordDatabase database, ILogger<ArcadeProgressRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ArcadeLevelRecord>> GetLevelsAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = LevelsSql;
        return await ReadLevelsAsync(command).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<ArcadeLevelRecord> RecordLevelAsync(ArcadeLevelResult result, DateTime finishedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentOutOfRangeException.ThrowIfLessThan(result.Level, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(result.Score);
        if (result.Stars is < 0 or > ArcadeLevelDefinition.MaximumStars)
        {
            throw new ArgumentOutOfRangeException(nameof(result), result.Stars, "A level gives 0 to 3 stars.");
        }

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = RecordLevelSql;
            command.Parameters.AddWithValue("@WorldId", result.WorldId);
            command.Parameters.AddWithValue("@Level", result.Level);
            command.Parameters.AddWithValue("@Stars", result.Stars);
            command.Parameters.AddWithValue("@Score", result.Score);
            command.Parameters.AddWithValue("@Cleared", result.Cleared ? 1 : 0);
            command.Parameters.AddWithValue("@ClearedAt", result.Cleared ? FormatInstant(finishedAtUtc) : DBNull.Value);
            command.Parameters.AddWithValue("@UpdatedAt", FormatInstant(finishedAtUtc));
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        ArcadeLevelRecord saved;
        using (SqliteCommand read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = LevelSql;
            read.Parameters.AddWithValue("@WorldId", result.WorldId);
            read.Parameters.AddWithValue("@Level", result.Level);
            IReadOnlyList<ArcadeLevelRecord> rows = await ReadLevelsAsync(read).ConfigureAwait(false);
            saved = rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"The saved progress of {result.WorldId} level {result.Level} could not be read back.");
        }

        await transaction.CommitAsync().ConfigureAwait(false);
        return saved;
    }

    /// <inheritdoc/>
    public async Task RecordRunAsync(ArcadeRunRecord run)
    {
        ArgumentNullException.ThrowIfNull(run);
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = RecordRunSql;
        command.Parameters.AddWithValue("@Mode", run.Mode.ToString());
        command.Parameters.AddWithValue("@WorldId", run.WorldId is { } world ? world : DBNull.Value);
        command.Parameters.AddWithValue("@Seed", run.Seed.Code);
        command.Parameters.AddWithValue("@Outcome", run.Outcome.ToString());
        command.Parameters.AddWithValue("@Score", run.Score);
        command.Parameters.AddWithValue("@LevelsCleared", run.LevelsCleared);
        command.Parameters.AddWithValue("@LastLevel", run.LastLevel);
        command.Parameters.AddWithValue("@WordsFound", run.WordsFound);
        command.Parameters.AddWithValue("@LongestWord", run.LongestWord);
        command.Parameters.AddWithValue("@BestCombo", run.BestComboHundredths);
        command.Parameters.AddWithValue("@Fevers", run.Fevers);
        command.Parameters.AddWithValue("@LettersUsed", run.LettersUsed);
        command.Parameters.AddWithValue("@PlaySeconds", run.PlayTime.TotalSeconds);
        command.Parameters.AddWithValue("@StartedAt", FormatInstant(run.StartedAtUtc));
        command.Parameters.AddWithValue("@FinishedAt", FormatInstant(run.FinishedAtUtc));
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>The bests are summed from the runs that can be read, the same runs the lists show.</remarks>
    public async Task<ArcadeBests> GetBestsAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = AllRunsSql;
        List<ArcadeRunRecord> runs = await ReadRunsAsync(command).ConfigureAwait(false);
        List<ArcadeRunRecord> endless = [.. runs.Where(run => run.Mode == ArcadeMode.Endless)];
        List<ArcadeRunRecord> levelRuns = [.. runs.Where(run => run.Mode == ArcadeMode.LevelRun)];
        return new ArcadeBests(
            endless.Count,
            endless.Select(run => run.Score).DefaultIfEmpty(0).Max(),
            endless.Select(run => run.PlayTime).DefaultIfEmpty(TimeSpan.Zero).Max(),
            levelRuns.Count,
            levelRuns.Select(run => run.Score).DefaultIfEmpty(0).Max());
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ArcadeRunRecord>> GetTopRunsAsync(ArcadeMode mode, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = TopRunsSql;
        command.Parameters.AddWithValue("@Mode", mode.ToString());
        command.Parameters.AddWithValue("@Count", count);
        return await ReadRunsAsync(command).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ArcadeRunRecord>> GetWeeklyScoresAsync(string weekId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(weekId);
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT " + RunColumns + " FROM ArcadeRuns WHERE Mode='WeeklyGauntlet' AND WorldId=@Week AND Outcome<>'Quit' ORDER BY Score DESC, FinishedAt, Id LIMIT 10";
        command.Parameters.AddWithValue("@Week", weekId);
        return await ReadRunsAsync(command).ConfigureAwait(false);
    }

    private static string FormatInstant(DateTime instant) =>
        DateTime.SpecifyKind(instant, DateTimeKind.Utc).ToString(RoundTripFormat, CultureInfo.InvariantCulture);

    private static bool TryParseInstant(string text, out DateTime instant) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out instant);

    private static bool TryParseName<T>(string text, out T value)
        where T : struct, Enum =>
        Enum.TryParse(text, ignoreCase: false, out value) && Enum.IsDefined(value) && string.Equals(value.ToString(), text, StringComparison.Ordinal);

    private async Task<IReadOnlyList<ArcadeLevelRecord>> ReadLevelsAsync(SqliteCommand command)
    {
        List<ArcadeLevelRecord> levels = [];
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            DateTime? firstCleared = null;
            if (!await reader.IsDBNullAsync(6).ConfigureAwait(false))
            {
                if (!TryParseInstant(reader.GetString(6), out DateTime cleared))
                {
                    LogUnreadable("level", reader.GetString(0), reader.GetInt32(1));
                    continue;
                }

                firstCleared = cleared;
            }

            levels.Add(new ArcadeLevelRecord(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), firstCleared));
        }

        return levels;
    }

    private async Task<List<ArcadeRunRecord>> ReadRunsAsync(SqliteCommand command)
    {
        List<ArcadeRunRecord> runs = [];
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            if (TryReadRun(reader) is { } run)
            {
                runs.Add(run);
            }
        }

        return runs;
    }

    private ArcadeRunRecord? TryReadRun(SqliteDataReader reader)
    {
        string modeText = reader.GetString(0);
        string seedText = reader.GetString(2);
        string outcomeText = reader.GetString(3);
        if (!TryParseName(modeText, out ArcadeMode mode) || !BoardSeed.TryParse(seedText, out BoardSeed seed)
            || !TryParseName(outcomeText, out ArcadeRunOutcome outcome)
            || !TryParseInstant(reader.GetString(13), out DateTime started) || !TryParseInstant(reader.GetString(14), out DateTime finished))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Skipping an unreadable Arcade run: {Mode} {Seed} {Outcome}", modeText, seedText, outcomeText);
            }

            return null;
        }

        return new ArcadeRunRecord
        {
            Mode = mode,
            WorldId = reader.IsDBNull(1) ? null : reader.GetString(1),
            Seed = seed,
            Outcome = outcome,
            Score = reader.GetInt32(4),
            LevelsCleared = reader.GetInt32(5),
            LastLevel = reader.GetInt32(6),
            WordsFound = reader.GetInt32(7),
            LongestWord = reader.GetString(8),
            BestComboHundredths = reader.GetInt32(9),
            Fevers = reader.GetInt32(10),
            LettersUsed = reader.GetString(11),
            PlayTime = TimeSpan.FromSeconds(reader.GetDouble(12)),
            StartedAtUtc = started,
            FinishedAtUtc = finished,
        };
    }

    private void LogUnreadable(string what, string worldId, int level)
    {
        if (_logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning("Skipping an unreadable Arcade {What} record: {World} level {Level}", what, worldId, level);
        }
    }
}
