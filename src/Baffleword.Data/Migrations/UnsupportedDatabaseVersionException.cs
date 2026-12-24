// <copyright file="UnsupportedDatabaseVersionException.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using System.Globalization;

/// <summary>
/// Thrown when a database reports a schema version this build cannot work with, usually because a
/// newer Baffleword created it. The database is left exactly as it was.
/// </summary>
public sealed class UnsupportedDatabaseVersionException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnsupportedDatabaseVersionException"/> class.
    /// </summary>
    public UnsupportedDatabaseVersionException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UnsupportedDatabaseVersionException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    public UnsupportedDatabaseVersionException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UnsupportedDatabaseVersionException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public UnsupportedDatabaseVersionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UnsupportedDatabaseVersionException"/> class for a
    /// database whose schema version is outside the range this build supports.
    /// </summary>
    /// <param name="databaseVersion">The schema version the database reports.</param>
    /// <param name="supportedVersion">The newest schema version this build supports.</param>
    public UnsupportedDatabaseVersionException(int databaseVersion, int supportedVersion)
        : base(BuildMessage(databaseVersion, supportedVersion))
    {
        DatabaseVersion = databaseVersion;
        SupportedVersion = supportedVersion;
    }

    /// <summary>
    /// Gets the schema version the database reports.
    /// </summary>
    public int DatabaseVersion { get; }

    /// <summary>
    /// Gets the newest schema version this build supports.
    /// </summary>
    public int SupportedVersion { get; }

    private static string BuildMessage(int databaseVersion, int supportedVersion)
    {
        const string NewerFormat =
            "The database has schema version {0}, but this build of Baffleword supports up to version {1}. "
            + "A newer Baffleword created it. Update Baffleword to open it. The database was not modified.";
        const string InvalidFormat =
            "The database has schema version {0}, which is not a Baffleword schema version (this build supports 0 to {1}). "
            + "The database was not modified.";

        string format = databaseVersion > supportedVersion ? NewerFormat : InvalidFormat;
        return string.Format(CultureInfo.InvariantCulture, format, databaseVersion, supportedVersion);
    }
}
