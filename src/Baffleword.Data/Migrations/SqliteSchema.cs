// <copyright file="SqliteSchema.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

/// <summary>
/// Small schema helpers shared by the runner and the migrations. Every command joins the caller's
/// transaction when one is given.
/// </summary>
internal static class SqliteSchema
{
    /// <summary>
    /// Reads <c>PRAGMA user_version</c>, the schema version stored in the database header.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The active transaction, or <see langword="null"/> outside one.</param>
    /// <returns>The stored schema version; 0 for a new database or one created before versioning.</returns>
    public static int ReadUserVersion(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        object? result = command.ExecuteScalar();
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Writes <c>PRAGMA user_version</c>. Inside a transaction the change commits or rolls back with it.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The active transaction.</param>
    /// <param name="version">The schema version to store.</param>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "PRAGMA values cannot be bound as parameters; the text is built only from an int formatted with the invariant culture.")]
    public static void WriteUserVersion(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {version}");
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Runs schema SQL inside the migration's transaction.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The migration's transaction.</param>
    /// <param name="sql">The SQL to run; always a compile-time constant from a migration class.</param>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Callers pass compile-time constant DDL from the migration classes; no user input reaches this method.")]
    public static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Reports whether a table has a column.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The migration's transaction.</param>
    /// <param name="table">The table name.</param>
    /// <param name="column">The column name.</param>
    /// <returns><see langword="true"/> when the column exists.</returns>
    public static bool ColumnExists(SqliteConnection connection, SqliteTransaction transaction, string table, string column)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info(@Table) WHERE name = @Column";
        command.Parameters.AddWithValue("@Table", table);
        command.Parameters.AddWithValue("@Column", column);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>
    /// Gets the first column of an index.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The migration's transaction.</param>
    /// <param name="index">The index name.</param>
    /// <returns>The index's leading column name, or <see langword="null"/> when the index does not exist.</returns>
    public static string? IndexLeadingColumn(SqliteConnection connection, SqliteTransaction transaction, string index)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT name FROM pragma_index_info(@Index) WHERE seqno = 0";
        command.Parameters.AddWithValue("@Index", index);
        return command.ExecuteScalar() as string;
    }
}
