// <copyright file="DatabaseMigrationException.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using System.Globalization;

/// <summary>
/// Thrown when a migration step fails. That step's transaction has been rolled back, so the database
/// stays at the schema version it had before the step.
/// </summary>
public sealed class DatabaseMigrationException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationException"/> class.
    /// </summary>
    public DatabaseMigrationException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    public DatabaseMigrationException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public DatabaseMigrationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationException"/> class for a failed step.
    /// </summary>
    /// <param name="migration">The migration that failed.</param>
    /// <param name="schemaVersion">The schema version the database stays at after the rollback.</param>
    /// <param name="innerException">The error the migration raised.</param>
    public DatabaseMigrationException(IMigration migration, int schemaVersion, Exception innerException)
        : base(BuildMessage(migration, schemaVersion), innerException)
    {
        Version = migration.Version;
        SchemaVersion = schemaVersion;
    }

    /// <summary>
    /// Gets the version of the migration that failed.
    /// </summary>
    public int Version { get; }

    /// <summary>
    /// Gets the schema version the database stays at after the rollback.
    /// </summary>
    public int SchemaVersion { get; }

    private static string BuildMessage(IMigration migration, int schemaVersion)
    {
        ArgumentNullException.ThrowIfNull(migration);
        return string.Format(
            CultureInfo.InvariantCulture,
            "Database migration {0} ({1}) failed and was rolled back. The database stays at schema version {2}.",
            migration.Version,
            migration.Description,
            schemaVersion);
    }
}
