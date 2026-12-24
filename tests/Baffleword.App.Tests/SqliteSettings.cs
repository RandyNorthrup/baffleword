// <copyright file="SqliteSettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// The real settings table: a migrated SQLite database in a folder of its own, deleted when the test ends. Each call to
/// <see cref="OpenAsync"/> opens a new repository on the same file, as a new start of the game would.
/// </summary>
internal sealed class SqliteSettings : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
    private readonly List<BafflewordDatabase> _databases = [];

    public async Task<SettingsRepository> OpenAsync()
    {
        Directory.CreateDirectory(_directory);
        string connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_directory, "baffleword.db"), Pooling = false }.ToString();
        var database = new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance);
        _databases.Add(database);
        await database.InitializeAsync();
        return new SettingsRepository(database, NullLogger<SettingsRepository>.Instance);
    }

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // A file still held by the OS is left for the temp folder's own clean-up.
        }
    }
}
