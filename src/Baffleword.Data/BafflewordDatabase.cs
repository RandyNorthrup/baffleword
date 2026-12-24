// <copyright file="BafflewordDatabase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data;

using Baffleword.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// SQLite database management for the Baffleword application.
/// </summary>
public sealed class BafflewordDatabase : IBafflewordDatabase
{
    private readonly string _connectionString;
    private readonly ILogger<BafflewordDatabase> _logger;
    private readonly MigrationRunner _migrationRunner;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="BafflewordDatabase"/> class with the full
    /// Baffleword schema history (<see cref="SchemaMigrations"/>).
    /// </summary>
    /// <param name="connectionString">The SQLite connection string.</param>
    /// <param name="logger">The logger instance.</param>
    public BafflewordDatabase(string connectionString, ILogger<BafflewordDatabase> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _migrationRunner = new MigrationRunner(SchemaMigrations.Create(logger), logger);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BafflewordDatabase"/> class with a custom
    /// migration list, for tests that need a shorter or failing schema history.
    /// </summary>
    /// <param name="connectionString">The SQLite connection string.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="migrations">The migrations to run, numbered 1 to N in order.</param>
    public BafflewordDatabase(string connectionString, ILogger<BafflewordDatabase> logger, IEnumerable<IMigration> migrations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _migrationRunner = new MigrationRunner(migrations, logger);
    }

    /// <summary>
    /// Gets the newest schema version this instance migrates to and will open.
    /// </summary>
    public int SupportedSchemaVersion => _migrationRunner.LatestVersion;

    /// <inheritdoc/>
    /// <remarks>
    /// Runs every pending migration in order (see <see cref="MigrationRunner"/>). Throws
    /// <see cref="UnsupportedDatabaseVersionException"/>, without writing anything, when the database
    /// was created by a newer Baffleword, and <see cref="DatabaseMigrationException"/> when a step fails
    /// (that step is rolled back).
    /// </remarks>
    public async Task InitializeAsync()
    {
        _logger.LogInformation("Initializing database");

        using SqliteConnection connection = CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);

        MigrationResult result = _migrationRunner.Migrate(connection);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Database initialized successfully at schema version {Version} ({AppliedCount} migrations applied)",
                result.EndVersion,
                result.AppliedVersions.Count);
        }
    }

    /// <summary>
    /// Creates a new <see cref="SqliteConnection"/> to the database.
    /// </summary>
    /// <returns>A new connection (not yet opened).</returns>
    public SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _logger.LogDebug("Database disposed");
        }
    }
}
