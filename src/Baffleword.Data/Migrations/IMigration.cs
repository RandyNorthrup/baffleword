// <copyright file="IMigration.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// One numbered step in the database schema history.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="MigrationRunner"/> applies migrations in ascending <see cref="Version"/> order. Each
/// one runs inside its own transaction, and the runner stores the version in
/// <c>PRAGMA user_version</c> in that same transaction, so a step either lands completely or not at all.
/// </para>
/// <para>
/// A migration that has shipped never changes. A later schema change goes in a new migration with the
/// next version number. Every migration must also be idempotent against a schema that already has its
/// changes: databases created before schema versioning existed report version 0 even though they
/// already hold the version 1 tables.
/// </para>
/// </remarks>
public interface IMigration
{
    /// <summary>
    /// Gets the schema version this migration produces. Versions start at 1 and have no gaps.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// Gets a short description of the change, used in logs and error messages.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Applies the schema change.
    /// </summary>
    /// <param name="connection">The open connection to migrate.</param>
    /// <param name="transaction">
    /// The transaction the runner opened for this step. Every command must run inside it.
    /// </param>
    void Apply(SqliteConnection connection, SqliteTransaction transaction);
}
