// <copyright file="Migration007ArcadeIntroCards.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema step 7: the Arcade's intro cards. <c>ArcadeIntroCards</c> holds one row per card the player has seen, with when,
/// so each card shows once across restarts. It is created only when missing, so the step is safe to run again, and
/// nothing earlier is touched.
/// </summary>
public sealed class Migration007ArcadeIntroCards : IMigration
{
    private const string CreateSql = """
        CREATE TABLE IF NOT EXISTS ArcadeIntroCards (
            CardId TEXT NOT NULL PRIMARY KEY CHECK (length(CardId) > 0),
            SeenAt TEXT NOT NULL
        )
        """;

    /// <inheritdoc/>
    public int Version => 7;

    /// <inheritdoc/>
    public string Description => "Arcade intro cards: the cards the player has seen";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
