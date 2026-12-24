// <copyright file="PlayerJournalStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using System.Globalization;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>Transactional local journal. Retried board saves and reward clicks are idempotent.</summary>
/// <param name="database">Player profile.</param>
public sealed class PlayerJournalStore(BafflewordDatabase database) : IPlayerJournalStore
{
    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public async Task RecordAsync(PlayerActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (activity.Experience == 0)
        {
            return;
        }

        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteTransaction tx = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "INSERT INTO PlayerActivity(Id,XP) VALUES($id,$xp) ON CONFLICT(Id) DO UPDATE SET XP=excluded.XP WHERE excluded.XP>PlayerActivity.XP";
        command.Parameters.AddWithValue("$id", activity.Id);
        command.Parameters.AddWithValue("$xp", activity.Experience);
        bool changed = await command.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;

        foreach (DailyQuest quest in DailyQuest.For(activity.Day))
        {
            int amount = activity.Amount(quest.Counter);
            if (amount > 0)
            {
                using SqliteCommand progress = connection.CreateCommand();
                progress.Transaction = tx;
                progress.CommandText = "SELECT Amount FROM QuestContributions WHERE Activity=$id AND Day=$day AND Quest=$quest";
                progress.Parameters.AddWithValue("$id", activity.Id);
                progress.Parameters.AddWithValue("$day", DayKey(activity.Day));
                progress.Parameters.AddWithValue("$quest", quest.Id);
                int previous = Convert.ToInt32(await progress.ExecuteScalarAsync().ConfigureAwait(false), CultureInfo.InvariantCulture);
                if (previous >= amount)
                {
                    continue;
                }

                progress.CommandText = """
                    INSERT INTO QuestContributions(Activity,Day,Quest,Amount) VALUES($id,$day,$quest,$amount)
                    ON CONFLICT(Activity,Day,Quest) DO UPDATE SET Amount=excluded.Amount;
                    INSERT INTO DailyQuests(Day,Quest,Count) VALUES($day,$quest,MIN($target,$delta))
                    ON CONFLICT(Day,Quest) DO UPDATE SET Count=MIN($target,DailyQuests.Count+$delta);
                    """;
                progress.Parameters.AddWithValue("$target", quest.Target);
                progress.Parameters.AddWithValue("$amount", amount);
                progress.Parameters.AddWithValue("$delta", amount - previous);
                await progress.ExecuteNonQueryAsync().ConfigureAwait(false);
                changed = true;
            }
        }

        await tx.CommitAsync().ConfigureAwait(false);
        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <inheritdoc/>
    public async Task<PlayerJournal> ReadAsync(DateOnly day)
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT xp.Value,q.Quest,q.Count,q.Claimed
            FROM (SELECT COALESCE(SUM(XP),0) AS Value FROM PlayerActivity) xp
            LEFT JOIN DailyQuests q ON q.Day=$day
            """;
        command.Parameters.AddWithValue("$day", DayKey(day));
        var rows = new Dictionary<string, (int Count, bool Claimed)>(StringComparer.Ordinal);
        long xp = 0;
        using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            xp = reader.GetInt64(0);
            if (!await reader.IsDBNullAsync(1).ConfigureAwait(false))
            {
                rows.Add(reader.GetString(1), (reader.GetInt32(2), reader.GetBoolean(3)));
            }
        }

        return new PlayerJournal(xp, [.. DailyQuest.For(day).Select(q => new QuestStanding(q, rows.GetValueOrDefault(q.Id).Count, rows.GetValueOrDefault(q.Id).Claimed))]);
    }

    /// <inheritdoc/>
    public async Task<string?> ClaimAsync(DateOnly day, string questId)
    {
        DailyQuest? quest = DailyQuest.For(day).FirstOrDefault(q => q.Id == questId);
        if (quest is null)
        {
            return null;
        }

        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteTransaction tx = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        using SqliteCommand claim = connection.CreateCommand();
        claim.Transaction = tx;
        claim.CommandText = "UPDATE DailyQuests SET Claimed=1 WHERE Day=$day AND Quest=$quest AND Count >= $target AND Claimed=0";
        claim.Parameters.AddWithValue("$day", DayKey(day));
        claim.Parameters.AddWithValue("$quest", quest.Id);
        claim.Parameters.AddWithValue("$target", quest.Target);
        if (await claim.ExecuteNonQueryAsync().ConfigureAwait(false) != 1)
        {
            return null;
        }

        int coins = quest.Coins;
        string? charge = quest.Gem ? await BankGemAsync(connection, tx, day).ConfigureAwait(false) : null;
        if (quest.Gem && charge is null)
        {
            coins += ArcadeCatalog.Default.Tuning.Tiles.GemFullBankCoins;
        }

        using SqliteCommand wallet = connection.CreateCommand();
        wallet.Transaction = tx;
        wallet.CommandText = """
            INSERT INTO ArcadeWallet(Id,Coins,TotalEarned,TotalSpent,Loadout,UpdatedAt)
            VALUES(1,$start+$coins,$coins,0,'',strftime('%Y-%m-%dT%H:%M:%f0000Z','now'))
            ON CONFLICT(Id) DO UPDATE SET Coins=ArcadeWallet.Coins+$coins,TotalEarned=ArcadeWallet.TotalEarned+$coins,UpdatedAt=excluded.UpdatedAt
            """;
        wallet.Parameters.AddWithValue("$start", ArcadeCatalog.Default.Economy.StartingCoins);
        wallet.Parameters.AddWithValue("$coins", coins);
        await wallet.ExecuteNonQueryAsync().ConfigureAwait(false);
        await tx.CommitAsync().ConfigureAwait(false);
        Changed?.Invoke(this, EventArgs.Empty);
        return charge is null ? $"+{coins} coins" : $"+{coins} coins · {charge} ×1";
    }

    /// <inheritdoc/>
    public async Task<int> WitnessWeatherAsync(WeatherKind weather)
    {
        using SqliteConnection connection = database.CreateConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO WitnessedWeather(Kind) VALUES($kind); SELECT COUNT(*) FROM WitnessedWeather";
        command.Parameters.AddWithValue("$kind", WeatherKinds.IdOf(weather));
        return Convert.ToInt32(await command.ExecuteScalarAsync().ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<string?> BankGemAsync(SqliteConnection connection, SqliteTransaction tx, DateOnly day)
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        for (int i = 0; i < economy.Consumables.Count; i++)
        {
            ConsumableDefinition item = economy.Consumables[(day.DayNumber + i) % economy.Consumables.Count];
            using SqliteCommand gem = connection.CreateCommand();
            gem.Transaction = tx;
            gem.CommandText = "INSERT INTO ArcadeBank(ConsumableId,Count) VALUES($id,1) ON CONFLICT(ConsumableId) DO UPDATE SET Count=ArcadeBank.Count+1 WHERE ArcadeBank.Count<$cap";
            gem.Parameters.AddWithValue("$id", item.Id);
            gem.Parameters.AddWithValue("$cap", economy.StackCap);
            if (await gem.ExecuteNonQueryAsync().ConfigureAwait(false) == 1)
            {
                return item.Name;
            }
        }

        return null;
    }
}
