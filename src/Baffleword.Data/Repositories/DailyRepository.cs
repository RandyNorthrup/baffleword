// <copyright file="DailyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// SQLite Daily records (<c>DailyResults</c>, one row per date and board) and the streak (<c>DailyStreak</c>), from
/// schema version 4.
/// </summary>
/// <remarks>
/// The table's primary key (date, board) refuses a second attempt outright, and every update after the first insert
/// only touches a row whose outcome is still <c>Started</c>, so a finished attempt is never changed again. Finishing a
/// completed attempt and moving the streak share one transaction.
/// </remarks>
public sealed class DailyRepository : IDailyRepository
{
    private const string IsoDateFormat = "yyyy-MM-dd";
    private const string RoundTripFormat = "O";

    private const string Columns = "DailyDate, GameMode, Seed, Outcome, Score, WordsFound, TotalWords, LongestWord, StartedAt, FinishedAt";

    private const string BeginSql = """
        INSERT OR IGNORE INTO DailyResults (DailyDate, GameMode, Seed, Outcome, StartedAt)
        VALUES (@DailyDate, @GameMode, @Seed, 'Started', @StartedAt)
        """;

    private const string ProgressSql = """
        UPDATE DailyResults
        SET Score = @Score, WordsFound = @WordsFound, TotalWords = @TotalWords, LongestWord = @LongestWord
        WHERE DailyDate = @DailyDate AND GameMode = @GameMode AND Outcome = 'Started'
        """;

    private const string FinishSql = """
        UPDATE DailyResults
        SET Outcome = @Outcome, Score = @Score, WordsFound = @WordsFound, TotalWords = @TotalWords,
            LongestWord = @LongestWord, FinishedAt = @FinishedAt
        WHERE DailyDate = @DailyDate AND GameMode = @GameMode AND Outcome = 'Started'
        """;

    private const string DaySql = "SELECT " + Columns + " FROM DailyResults WHERE DailyDate = @DailyDate";

    private const string TopSql = "SELECT " + Columns + """
         FROM DailyResults
        WHERE GameMode = @GameMode
        ORDER BY Score DESC, DailyDate DESC
        LIMIT @Count
        """;

    private const string StreakSql = "SELECT CurrentStreak, BestStreak, LastCompletedDate FROM DailyStreak WHERE Id = 1";

    private const string SaveStreakSql = """
        INSERT INTO DailyStreak (Id, CurrentStreak, BestStreak, LastCompletedDate, UpdatedAt)
        VALUES (1, @CurrentStreak, @BestStreak, @LastCompletedDate, @UpdatedAt)
        ON CONFLICT(Id) DO UPDATE SET
            CurrentStreak = excluded.CurrentStreak,
            BestStreak = excluded.BestStreak,
            LastCompletedDate = excluded.LastCompletedDate,
            UpdatedAt = excluded.UpdatedAt
        """;

    private readonly BafflewordDatabase _database;
    private readonly ILogger<DailyRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyRepository"/> class.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="logger">The logger instance.</param>
    public DailyRepository(BafflewordDatabase database, ILogger<DailyRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<bool> TryBeginAsync(DailyResult attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = BeginSql;
        AddKey(command, attempt.Date, attempt.Board);
        command.Parameters.AddWithValue("@Seed", attempt.Seed.Code);
        command.Parameters.AddWithValue("@StartedAt", FormatInstant(attempt.StartedAtUtc));
        return await command.ExecuteNonQueryAsync().ConfigureAwait(false) == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> SaveProgressAsync(DailyResult progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = ProgressSql;
        AddKey(command, progress.Date, progress.Board);
        AddFigures(command, progress);
        return await command.ExecuteNonQueryAsync().ConfigureAwait(false) == 1;
    }

    /// <inheritdoc/>
    public async Task<DailyFinish> FinishAsync(DailyResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Outcome == DailyOutcome.Started)
        {
            throw new ArgumentException("A finished Daily is Completed or Quit, not Started.", nameof(result));
        }

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);

        int finished;
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = FinishSql;
            AddKey(command, result.Date, result.Board);
            AddFigures(command, result);
            command.Parameters.AddWithValue("@Outcome", result.Outcome.ToString());
            command.Parameters.AddWithValue("@FinishedAt", result.FinishedAtUtc is { } at ? FormatInstant(at) : DBNull.Value);
            finished = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        DailyStreak streak = await ReadStreakAsync(connection, transaction).ConfigureAwait(false);
        if (finished == 1 && result.Outcome == DailyOutcome.Completed)
        {
            streak = streak.Complete(result.Date);
            using SqliteCommand save = connection.CreateCommand();
            save.Transaction = transaction;
            save.CommandText = SaveStreakSql;
            save.Parameters.AddWithValue("@CurrentStreak", streak.Current);
            save.Parameters.AddWithValue("@BestStreak", streak.Best);
            save.Parameters.AddWithValue("@LastCompletedDate", streak.LastCompleted is { } last ? FormatDate(last) : DBNull.Value);
            save.Parameters.AddWithValue("@UpdatedAt", result.FinishedAtUtc is { } updated ? FormatInstant(updated) : DBNull.Value);
            await save.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        await transaction.CommitAsync().ConfigureAwait(false);
        if (finished != 1 && _logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning("Daily {Date} {Board} had no attempt being played; its {Outcome} result was not stored", FormatDate(result.Date), result.Board, result.Outcome);
        }

        return new DailyFinish(finished == 1, streak);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DailyResult>> GetDayAsync(DateOnly day)
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = DaySql;
        command.Parameters.AddWithValue("@DailyDate", FormatDate(day));
        List<DailyResult> results = await ReadResultsAsync(command).ConfigureAwait(false);
        return [.. results.OrderBy(result => result.Board)];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = TopSql;
        command.Parameters.AddWithValue("@GameMode", board.ToString());
        command.Parameters.AddWithValue("@Count", count);
        return await ReadResultsAsync(command).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<DailyStreak> GetStreakAsync()
    {
        using SqliteConnection connection = _database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        return await ReadStreakAsync(connection, transaction: null).ConfigureAwait(false);
    }

    private static string FormatDate(DateOnly date) => date.ToString(IsoDateFormat, CultureInfo.InvariantCulture);

    private static string FormatInstant(DateTime instant) =>
        DateTime.SpecifyKind(instant, DateTimeKind.Utc).ToString(RoundTripFormat, CultureInfo.InvariantCulture);

    private static bool TryParseDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text, IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static DateTime ParseInstant(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static void AddKey(SqliteCommand command, DateOnly date, GameMode board)
    {
        command.Parameters.AddWithValue("@DailyDate", FormatDate(date));
        command.Parameters.AddWithValue("@GameMode", board.ToString());
    }

    private static void AddFigures(SqliteCommand command, DailyResult result)
    {
        command.Parameters.AddWithValue("@Score", result.Score);
        command.Parameters.AddWithValue("@WordsFound", result.WordsFound);
        command.Parameters.AddWithValue("@TotalWords", result.TotalWords);
        command.Parameters.AddWithValue("@LongestWord", result.LongestWord);
    }

    private static DailyStreak Repaired(long current, long best, DateOnly? last)
    {
        // A hand-edited or damaged row is read as the nearest consistent streak instead of failing every Daily screen.
        int run = last is null ? 0 : (int)Math.Clamp(current, 1, int.MaxValue);
        int longest = (int)Math.Clamp(best, run, int.MaxValue);
        return new DailyStreak(run, longest, run == 0 ? null : last);
    }

    private static async Task<DailyStreak> ReadStreakAsync(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = StreakSql;
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        if (!await reader.ReadAsync().ConfigureAwait(false))
        {
            return DailyStreak.None;
        }

        bool noDate = await reader.IsDBNullAsync(2).ConfigureAwait(false);
        DateOnly? last = !noDate && TryParseDate(reader.GetString(2), out DateOnly parsed) ? parsed : null;
        return Repaired(reader.GetInt64(0), reader.GetInt64(1), last);
    }

    private async Task<List<DailyResult>> ReadResultsAsync(SqliteCommand command)
    {
        List<DailyResult> results = [];
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            if (TryRead(reader) is { } result)
            {
                results.Add(result);
            }
        }

        return results;
    }

    private DailyResult? TryRead(SqliteDataReader reader)
    {
        string dateText = reader.GetString(0);
        string boardText = reader.GetString(1);
        string seedText = reader.GetString(2);
        string outcomeText = reader.GetString(3);
        if (!TryParseDate(dateText, out DateOnly date)
            || !Enum.TryParse(boardText, ignoreCase: false, out GameMode board) || !Enum.IsDefined(board)
            || !BoardSeed.TryParse(seedText, out BoardSeed seed)
            || !Enum.TryParse(outcomeText, ignoreCase: false, out DailyOutcome outcome) || !Enum.IsDefined(outcome))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Skipping an unreadable Daily record: {Date} {Board} {Seed} {Outcome}", dateText, boardText, seedText, outcomeText);
            }

            return null;
        }

        return new DailyResult(
            date,
            board,
            seed,
            outcome,
            reader.GetInt32(4),
            reader.GetInt32(5),
            reader.GetInt32(6),
            reader.GetString(7),
            ParseInstant(reader.GetString(8)),
            reader.IsDBNull(9) ? null : ParseInstant(reader.GetString(9)));
    }
}
