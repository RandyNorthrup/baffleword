// <copyright file="Sql.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Support;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

/// <summary>
/// Raw SQL and schema inspection for the tests, independent of the code under test.
/// </summary>
internal static class Sql
{
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Tests run constant SQL written in the test fixtures.")]
    public static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public static int UserVersion(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public static bool TableExists(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @Name";
        command.Parameters.AddWithValue("@Name", table);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    public static IReadOnlyList<ColumnInfo> Columns(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name, type, \"notnull\", dflt_value FROM pragma_table_info(@Table) ORDER BY cid";
        command.Parameters.AddWithValue("@Table", table);

        var columns = new List<ColumnInfo>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            columns.Add(new ColumnInfo(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt64(2) != 0,
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return columns;
    }

    public static IReadOnlyList<string> ColumnNames(SqliteConnection connection, string table)
    {
        return [.. Columns(connection, table).Select(column => column.Name)];
    }

    public static IReadOnlyList<string> IndexColumns(SqliteConnection connection, string index)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name, \"desc\" FROM pragma_index_xinfo(@Index) WHERE key = 1 ORDER BY seqno";
        command.Parameters.AddWithValue("@Index", index);

        var columns = new List<string>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            columns.Add(reader.GetInt64(1) != 0 ? reader.GetString(0) + " DESC" : reader.GetString(0));
        }

        return columns;
    }

    // Reads every row of a query as "Column=value|Column=value" text, NULL spelled out, for exact comparisons.
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Tests run constant SQL written in the test fixtures.")]
    public static IReadOnlyList<string> Rows(SqliteConnection connection, string query)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = query;

        var rows = new List<string>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            string[] fields = new string[reader.FieldCount];
            for (int i = 0; i < reader.FieldCount; i++)
            {
                string value = reader.IsDBNull(i)
                    ? "NULL"
                    : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? string.Empty;
                fields[i] = reader.GetName(i) + "=" + value;
            }

            rows.Add(string.Join('|', fields));
        }

        return rows;
    }

    // Reads the full schema text (tables and indexes) in a stable order.
    public static IReadOnlyList<string> SchemaText(SqliteConnection connection)
    {
        return Rows(connection, "SELECT type, name, tbl_name, sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type, name");
    }
}
