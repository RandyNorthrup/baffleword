// <copyright file="TempDatabase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Support;

using System.Security.Cryptography;
using Baffleword.Data;
using Baffleword.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// A real SQLite database file in its own temporary directory, deleted on dispose.
/// </summary>
internal sealed class TempDatabase : IDisposable
{
    public TempDatabase()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), "baffleword-data-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        FilePath = Path.Combine(DirectoryPath, "baffleword.db");

        // Pooling off: each connection really closes its file handle, so the file can be hashed and deleted.
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = FilePath, Pooling = false }.ToString();
    }

    public string DirectoryPath { get; }

    public string FilePath { get; }

    public string ConnectionString { get; }

    public BafflewordDatabase CreateDatabase()
    {
        return new BafflewordDatabase(ConnectionString, NullLogger<BafflewordDatabase>.Instance);
    }

    public BafflewordDatabase CreateDatabase(IEnumerable<IMigration> migrations)
    {
        return new BafflewordDatabase(ConnectionString, NullLogger<BafflewordDatabase>.Instance, migrations);
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Execute(string sql)
    {
        using SqliteConnection connection = Open();
        Sql.Execute(connection, transaction: null, sql);
    }

    public int UserVersion()
    {
        using SqliteConnection connection = Open();
        return Sql.UserVersion(connection);
    }

    public string FileSha256()
    {
        // ReadWrite sharing: SQLite may still hold the file open for writing in the same test.
        using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a leftover temp directory does not affect any test result.
        }
    }
}
