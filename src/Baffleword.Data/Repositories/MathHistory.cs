// <copyright file="MathHistory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Numeracy;
using Baffleword.Data.Models;
using Microsoft.Data.Sqlite;

/// <summary>Persists local math results and arbitrates ranked Daily Math starts.</summary>
/// <param name="database">The saved game.</param>
public sealed class MathHistory(BafflewordDatabase database)
{
    /// <summary>Claims the ranked attempt before revealing the board.</summary>
    /// <param name="id">Unique round identifier.</param>
    /// <param name="date">Local puzzle date.</param>
    /// <param name="code">Reproducible board rules.</param>
    /// <returns>Whether this was the first attempt.</returns>
    public async Task<bool> ReserveDailyAsync(Guid id, DateOnly date, MathBoardCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO MathRounds(Id, Mode, Style, BoardCode, Size, DailyDate)
            VALUES ($id, $mode, 'Daily', $code, $size, $date) ON CONFLICT(DailyDate) DO NOTHING
            """;
        BindBoard(command, id, code);
        command.Parameters.AddWithValue("$date", date.ToString("O", CultureInfo.InvariantCulture));
        return await command.ExecuteNonQueryAsync().ConfigureAwait(false) == 1;
    }

    /// <summary>Saves a finished result once, including a previously reserved Daily.</summary>
    /// <param name="id">Round identifier.</param>
    /// <param name="code">Rules used to deal.</param>
    /// <param name="style">Actual play style, including unranked practice.</param>
    /// <param name="round">Finished round.</param>
    /// <param name="day">Local date when the board was dealt.</param>
    /// <returns>The save operation.</returns>
    public async Task FinishAsync(Guid id, MathBoardCode code, string style, MathRound round, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(round);
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO MathRounds(Id, Mode, Style, BoardCode, Size, PlayedOn, Score, GoalsFound, Goals, Longest, Finished, DailyCompleted)
            VALUES ($id, $mode, $style, $code, $size, $day, $score, $found, $goals, $longest, 1, $daily)
            ON CONFLICT(Id) DO UPDATE SET PlayedOn=excluded.PlayedOn, Score=excluded.Score, GoalsFound=excluded.GoalsFound, Goals=excluded.Goals,
                Longest=excluded.Longest, Finished=1, DailyCompleted=excluded.DailyCompleted WHERE Finished=0
            """;
        BindBoard(command, id, code);
        command.Parameters.AddWithValue("$style", style);
        command.Parameters.AddWithValue("$day", day.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$score", round.Score);
        command.Parameters.AddWithValue("$found", round.Progress);
        command.Parameters.AddWithValue("$goals", round.Goal);
        command.Parameters.AddWithValue("$longest", round.LongestPath);
        command.Parameters.AddWithValue("$daily", style == "Daily" && round.Progress > 0);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>Reads lifetime results and Tournament leaders for one mode and board size.</summary>
    /// <param name="mode">Math puzzle mode.</param>
    /// <param name="size">Tiles per side.</param>
    /// <returns>Display-ready local standings.</returns>
    public async Task<MathRecordBook> StandingsAsync(MathPuzzleMode mode, int size)
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*), COALESCE(MAX(Score),0), COALESCE(SUM(GoalsFound),0), COALESCE(SUM(Goals),0), COALESCE(MAX(Longest),0)
            FROM MathRounds WHERE Mode=$mode AND Size=$size AND Finished=1
            """;
        command.Parameters.AddWithValue("$mode", mode.ToString());
        command.Parameters.AddWithValue("$size", size);
        long count, best, percent, longest;
        using (SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false))
        {
            await reader.ReadAsync().ConfigureAwait(false);
            count = reader.GetInt64(0);
            best = reader.GetInt64(1);
            long goals = reader.GetInt64(3);
            percent = goals == 0 ? 0 : reader.GetInt64(2) * 100 / goals;
            longest = reader.GetInt64(4);
        }

        command.CommandText = """
            SELECT Score, GoalsFound, Goals, Longest, PlayedOn FROM MathRounds WHERE Mode=$mode AND Size=$size
                AND Finished=1 AND Style='Tournament' ORDER BY Score DESC, rowid LIMIT 50
            """;
        using SqliteDataReader scores = await command.ExecuteReaderAsync().ConfigureAwait(false);
        List<MathScore> leaders = [];
        while (await scores.ReadAsync().ConfigureAwait(false))
        {
            leaders.Add(new MathScore(leaders.Count + 1, scores.GetInt32(0), $"{scores.GetInt32(1)} / {scores.GetInt32(2)}", scores.GetInt32(3), DateOnly.ParseExact(scores.GetString(4), "O", CultureInfo.InvariantCulture)));
        }

        return new MathRecordBook(count, best, percent, longest, leaders);
    }

    /// <summary>Checks whether a ranked attempt for this date has already started.</summary>
    /// <param name="day">Local puzzle date.</param>
    /// <returns>Whether the first start was claimed.</returns>
    public async Task<bool> DailyPlayedAsync(DateOnly day)
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM MathRounds WHERE DailyDate=$date)";
        command.Parameters.AddWithValue("$date", day.ToString("O", CultureInfo.InvariantCulture));
        return (long)(await command.ExecuteScalarAsync().ConfigureAwait(false))! != 0;
    }

    /// <summary>Counts consecutive completed puzzles up to today or yesterday.</summary>
    /// <param name="today">Local puzzle date.</param>
    /// <returns>Current streak in days.</returns>
    public async Task<int> StreakAsync(DateOnly today)
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT DailyDate FROM MathRounds WHERE DailyCompleted=1 AND DailyDate <= $date ORDER BY DailyDate DESC";
        command.Parameters.AddWithValue("$date", today.ToString("O", CultureInfo.InvariantCulture));
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        int streak = 0;
        DateOnly expected = today;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            DateOnly date = DateOnly.ParseExact(reader.GetString(0), "O", CultureInfo.InvariantCulture);
            if (date != expected && (streak != 0 || date != today.AddDays(-1)))
            {
                break;
            }

            streak++;
            expected = date.AddDays(-1);
        }

        return streak;
    }

    private static void BindBoard(SqliteCommand command, Guid id, MathBoardCode code)
    {
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$mode", code.Mode.ToString());
        command.Parameters.AddWithValue("$code", code.ToString());
        command.Parameters.AddWithValue("$size", code.Size);
    }
}
