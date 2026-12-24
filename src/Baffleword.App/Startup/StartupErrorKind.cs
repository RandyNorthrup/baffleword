// <copyright file="StartupErrorKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Startup;

/// <summary>
/// Why Baffleword could not start.
/// </summary>
public enum StartupErrorKind
{
    /// <summary>
    /// The saved data was written by a newer Baffleword. Nothing was changed.
    /// </summary>
    NewerDatabase,

    /// <summary>
    /// The saved data reports a schema version no Baffleword uses. Nothing was changed.
    /// </summary>
    UnreadableDatabase,

    /// <summary>
    /// A step that upgrades the saved data failed and was rolled back.
    /// </summary>
    MigrationFailed,

    /// <summary>
    /// Any other start-up failure.
    /// </summary>
    Unexpected,
}
