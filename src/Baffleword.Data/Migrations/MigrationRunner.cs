// <copyright file="MigrationRunner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// Brings a database up to the newest schema version it knows, tracked in <c>PRAGMA user_version</c>.
/// </summary>
/// <remarks>
/// <para>
/// Each pending migration runs in its own transaction (SQLite <c>BEGIN IMMEDIATE</c>), and the new
/// version is written in that same transaction. A step that throws is rolled back completely, so the
/// database keeps the version and data it had before the step, and the next start retries from there.
/// </para>
/// <para>
/// A database whose version is newer than <see cref="LatestVersion"/> is refused before anything is
/// written to it, so an older build never damages data a newer build created.
/// </para>
/// </remarks>
public sealed class MigrationRunner
{
    private readonly IMigration[] _migrations;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="MigrationRunner"/> class.
    /// </summary>
    /// <param name="migrations">The migrations, in order, numbered 1, 2, 3 and so on without gaps.</param>
    /// <param name="logger">The logger that records each step.</param>
    /// <exception cref="ArgumentException">The migrations are not numbered 1 to N in order.</exception>
    public MigrationRunner(IEnumerable<IMigration> migrations, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(migrations);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _migrations = [.. migrations];
        ValidateSequence(_migrations);
        LatestVersion = _migrations.Length;
    }

    /// <summary>
    /// Gets the newest schema version this runner can produce, and so the newest it will open.
    /// </summary>
    public int LatestVersion { get; }

    /// <summary>
    /// Applies every migration newer than the database's stored version, one transaction per step.
    /// </summary>
    /// <param name="connection">An open connection to the database.</param>
    /// <returns>The versions before and after the run, and the steps it applied.</returns>
    /// <exception cref="UnsupportedDatabaseVersionException">
    /// The database reports a version newer than <see cref="LatestVersion"/>, or a negative one. Nothing was written.
    /// </exception>
    /// <exception cref="DatabaseMigrationException">
    /// A step failed. That step was rolled back and the database keeps the version before it.
    /// </exception>
    public MigrationResult Migrate(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        int startVersion = SqliteSchema.ReadUserVersion(connection, transaction: null);
        EnsureSupported(startVersion);

        if (startVersion == LatestVersion)
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Database schema is current at version {Version}", startVersion);
            }

            return new MigrationResult(startVersion, startVersion, []);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Database schema is at version {FromVersion}; migrating to version {ToVersion}",
                startVersion,
                LatestVersion);
        }

        var applied = new List<int>();
        int schemaVersion = startVersion;
        foreach (IMigration migration in _migrations.Where(m => m.Version > startVersion))
        {
            if (ApplyStep(connection, migration, schemaVersion))
            {
                applied.Add(migration.Version);
            }

            schemaVersion = migration.Version;
        }

        int endVersion = SqliteSchema.ReadUserVersion(connection, transaction: null);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Database schema migrated from version {FromVersion} to version {ToVersion}",
                startVersion,
                endVersion);
        }

        return new MigrationResult(startVersion, endVersion, applied);
    }

    private static void ValidateSequence(IMigration[] migrations)
    {
        for (int index = 0; index < migrations.Length; index++)
        {
            IMigration migration = migrations[index]
                ?? throw new ArgumentException("The migration list contains a null entry.", nameof(migrations));

            int expected = index + 1;
            if (migration.Version != expected)
            {
                throw new ArgumentException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Migrations must be numbered 1, 2, 3 and so on, in order and without gaps: entry {index} has version {migration.Version}, expected {expected}."),
                    nameof(migrations));
            }
        }
    }

    private bool ApplyStep(SqliteConnection connection, IMigration migration, int schemaVersion)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Applying database migration {Version}: {Description}",
                migration.Version,
                migration.Description);
        }

        long started = Stopwatch.GetTimestamp();
        bool applied;
        try
        {
            applied = ApplyInTransaction(connection, migration);
        }
        catch (Exception ex) when (ex is not UnsupportedDatabaseVersionException and not OutOfMemoryException)
        {
            // ApplyInTransaction has already disposed (rolled back) the step's transaction.
            _logger.LogError(
                ex,
                "Database migration {Version} failed and was rolled back; the schema stays at version {SchemaVersion}",
                migration.Version,
                schemaVersion);
            throw new DatabaseMigrationException(migration, schemaVersion, ex);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            if (applied)
            {
                _logger.LogInformation(
                    "Applied database migration {Version} in {ElapsedMilliseconds:F0} ms",
                    migration.Version,
                    Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            else
            {
                _logger.LogInformation(
                    "Database migration {Version} was already applied by another connection; skipped",
                    migration.Version);
            }
        }

        return applied;
    }

    private bool ApplyInTransaction(SqliteConnection connection, IMigration migration)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();

        // BEGIN IMMEDIATE now holds the write lock. Re-read the version in case another process
        // migrated after Migrate read it.
        int versionInTransaction = SqliteSchema.ReadUserVersion(connection, transaction);
        EnsureSupported(versionInTransaction);
        if (versionInTransaction >= migration.Version)
        {
            return false;
        }

        migration.Apply(connection, transaction);
        SqliteSchema.WriteUserVersion(connection, transaction, migration.Version);
        transaction.Commit();
        return true;
    }

    private void EnsureSupported(int version)
    {
        if (version >= 0 && version <= LatestVersion)
        {
            return;
        }

        if (_logger.IsEnabled(LogLevel.Error))
        {
            _logger.LogError(
                "Refusing to open a database with schema version {Version}; this build supports versions 0 to {LatestVersion}. The database was not modified",
                version,
                LatestVersion);
        }

        throw new UnsupportedDatabaseVersionException(version, LatestVersion);
    }
}
