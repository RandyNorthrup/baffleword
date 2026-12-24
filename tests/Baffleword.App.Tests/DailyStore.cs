// <copyright file="DailyStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.Core.Daily;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// The real Daily service over a real SQLite database in its own temporary folder, on a manual clock in UTC. A second
/// service over the same file stands in for the game after a restart.
/// </summary>
internal sealed class DailyStore : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
    private readonly List<BafflewordDatabase> _databases = [];

    private DailyStore(ManualTimeProvider clock)
    {
        Clock = clock;
        Directory.CreateDirectory(_directory);
    }

    public ManualTimeProvider Clock { get; }

    public DailyService Service { get; private set; } = null!;

    public string ConnectionString =>
        new SqliteConnectionStringBuilder { DataSource = Path.Combine(_directory, "baffleword.db"), Pooling = false }.ToString();

    public static async Task<DailyStore> OpenAsync(DateTimeOffset now)
    {
        var store = new DailyStore(new ManualTimeProvider(now));
        store.Service = await store.RestartAsync();
        return store;
    }

    /// <summary>
    /// Opens the same database again, as the game does when it starts.
    /// </summary>
    /// <returns>A new Daily service over the stored records.</returns>
    public async Task<DailyService> RestartAsync()
    {
        var database = new BafflewordDatabase(ConnectionString, NullLogger<BafflewordDatabase>.Instance);
        _databases.Add(database);
        await database.InitializeAsync();
        return new DailyService(new DailyRepository(database, NullLogger<DailyRepository>.Instance), Clock, NullLogger<DailyService>.Instance);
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
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a leftover temp folder does not affect any result.
        }
    }
}
