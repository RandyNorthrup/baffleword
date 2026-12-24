// <copyright file="ArcadeRelicStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>A local, append-only creature loot ledger.</summary>
/// <param name="database">The player's profile.</param>
public sealed class ArcadeRelicStore(BafflewordDatabase database) : IArcadeRelicStore
{
    /// <inheritdoc/>
    public event EventHandler? Crafted;

    /// <inheritdoc/>
    public async Task CollectAsync(string eventId, string relic, int amount)
    {
        ArgumentException.ThrowIfNullOrEmpty(eventId);
        ArgumentException.ThrowIfNullOrEmpty(relic);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO ArcadeRelicDrops(Id,Relic,Amount) VALUES ($id,$relic,$amount) ON CONFLICT(Id) DO NOTHING";
        command.Parameters.AddWithValue("$id", eventId);
        command.Parameters.AddWithValue("$relic", relic);
        command.Parameters.AddWithValue("$amount", amount);
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, int>> ReadAsync()
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Relic,SUM(Amount) FROM ArcadeRelicDrops GROUP BY Relic ORDER BY Relic";
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            totals.Add(reader.GetString(0), reader.GetInt32(1));
        }

        return totals;
    }

    /// <inheritdoc/>
    public async Task<RelicInventory> InventoryAsync()
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT '',d.Relic,SUM(d.Amount)-COALESCE((SELECT SUM(c.Cost) FROM CraftedBoardStyles c WHERE c.Relic=d.Relic),0)
            FROM ArcadeRelicDrops d GROUP BY d.Relic
            UNION ALL SELECT Style,'',0 FROM CraftedBoardStyles
            """;
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var available = new Dictionary<string, int>(StringComparer.Ordinal);
        var owned = new HashSet<string>(StringComparer.Ordinal);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            string style = reader.GetString(0);
            if (style.Length == 0)
            {
                available.Add(reader.GetString(1), reader.GetInt32(2));
            }
            else
            {
                owned.Add(style);
            }
        }

        return new RelicInventory(available, owned);
    }

    /// <inheritdoc/>
    public async Task<bool> CraftAsync(ArcadeCosmetic style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.Relic is null || style.Cost <= 0 || !ArcadeCosmetic.All.Contains(style))
        {
            return false;
        }

        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO CraftedBoardStyles(Style,Relic,Cost) SELECT $style,$relic,$cost
            WHERE (SELECT COALESCE(SUM(Amount),0) FROM ArcadeRelicDrops WHERE Relic=$relic)
                -(SELECT COALESCE(SUM(Cost),0) FROM CraftedBoardStyles WHERE Relic=$relic) >= $cost
            ON CONFLICT(Style) DO NOTHING
            """;
        command.Parameters.AddWithValue("$style", style.Id);
        command.Parameters.AddWithValue("$relic", style.Relic);
        command.Parameters.AddWithValue("$cost", style.Cost);
        if (await command.ExecuteNonQueryAsync().ConfigureAwait(false) == 1)
        {
            Crafted?.Invoke(this, EventArgs.Empty);
            return true;
        }

        command.CommandText = "SELECT EXISTS(SELECT 1 FROM CraftedBoardStyles WHERE Style=$style)";
        return Convert.ToInt32(await command.ExecuteScalarAsync().ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture) == 1;
    }
}
