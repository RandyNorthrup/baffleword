// <copyright file="StartupError.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Startup;

using Baffleword.Data.Migrations;

/// <summary>
/// A start-up failure, described for the error screen.
/// </summary>
/// <param name="Kind">What went wrong.</param>
/// <param name="Details">The technical detail for a support request: the error's own message.</param>
/// <param name="LogDirectory">The folder that holds the log files.</param>
/// <param name="DatabasePath">The saved-data file.</param>
public sealed record StartupError(StartupErrorKind Kind, string Details, string LogDirectory, string DatabasePath)
{
    /// <summary>
    /// Describes the exception that stopped start-up. A database error anywhere in the exception's inner chain
    /// decides the kind.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="logDirectory">The folder that holds the log files.</param>
    /// <param name="databasePath">The saved-data file.</param>
    /// <returns>The description.</returns>
    public static StartupError FromException(Exception exception, string logDirectory, string databasePath)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case UnsupportedDatabaseVersionException unsupported:
                    StartupErrorKind kind = unsupported.DatabaseVersion > unsupported.SupportedVersion
                        ? StartupErrorKind.NewerDatabase
                        : StartupErrorKind.UnreadableDatabase;
                    return new StartupError(kind, unsupported.Message, logDirectory, databasePath);
                case DatabaseMigrationException migration:
                    return new StartupError(StartupErrorKind.MigrationFailed, migration.Message, logDirectory, databasePath);
                default:
                    break;
            }
        }

        return new StartupError(StartupErrorKind.Unexpected, $"{exception.GetType().Name}: {exception.Message}", logDirectory, databasePath);
    }
}
