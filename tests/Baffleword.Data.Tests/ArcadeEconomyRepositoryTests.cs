// <copyright file="ArcadeEconomyRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The Arcade economy on SQLite. A new player has nothing saved; a save and a load give back the coins, the
/// totals, the bank and the loadout (empty slots included) across restarts; a save replaces the bank; negative coins are
/// refused before anything is written; and the economy service over it pays, spends and takes as it saves.
/// </summary>
public sealed class ArcadeEconomyRepositoryTests : IDisposable
{
    private static readonly DateTime _at = new(2026, 10, 23, 9, 30, 0, DateTimeKind.Utc);

    private readonly TempDatabase _file = new();
    private readonly List<BafflewordDatabase> _databases = [];

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        _file.Dispose();
    }

    // The Continue's Extra Life lives in the bank like a consumable: bought in the shop, paid by a boss's first
    // defeat, spent on the failed screen, and kept across a restart, on real SQLite.
    [Fact]
    public async Task TheExtraLife_IsBoughtPaidAndSpent_InTheBank_AcrossARestart()
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        var shop = new ArcadeEconomyService(economy, await RepositoryAsync());
        await shop.LoadAsync();
        shop.Wallet.Earn(500);

        PurchaseResult bought = await shop.BuyAsync(ArcadeShop.ExtraLifeOffer(economy)!);
        await shop.AwardLevelAsync(new ArcadeLevelResult { WorldId = "meadow", Level = 11, Score = 5000, Stars = 2, BossDefeated = true, FirstBossDefeat = true });
        var restarted = new ArcadeEconomyService(economy, await RepositoryAsync());
        await restarted.LoadAsync();
        int held = restarted.Bank.CountOf("extra-life");
        bool spent = await restarted.TakeAsync("extra-life");
        var again = new ArcadeEconomyService(economy, await RepositoryAsync());
        await again.LoadAsync();

        bought.IsBought.Should().BeTrue();
        held.Should().Be(2, "one bought, one the boss's loot");
        spent.Should().BeTrue();
        again.Bank.CountOf("extra-life").Should().Be(1, "the one spent is gone after a restart");
    }

    [Fact]
    public async Task ANewPlayer_HasNothingSaved()
    {
        ArcadeEconomyRepository sut = await RepositoryAsync();

        (await sut.LoadAsync()).Should().BeNull();
    }

    [Fact]
    public async Task TheEconomy_SurvivesARestart_WithItsBankAndLoadout()
    {
        var state = new ArcadeEconomyState
        {
            Coins = 140,
            TotalEarned = 200,
            TotalSpent = 60,
            Bank = new Dictionary<string, int> { ["slow-mo"] = 2, ["hint"] = 5 },
            Loadout = ["slow-mo", null, "hint"],
        };
        await (await RepositoryAsync()).SaveAsync(state, _at);

        ArcadeEconomyState? loaded = await (await RepositoryAsync()).LoadAsync();

        loaded.Should().NotBeNull();
        (loaded!.Coins, loaded.TotalEarned, loaded.TotalSpent).Should().Be((140, 200L, 60L));
        loaded.Bank.Should().BeEquivalentTo(new Dictionary<string, int> { ["hint"] = 5, ["slow-mo"] = 2 });
        loaded.Loadout.Should().Equal("slow-mo", null, "hint");
    }

    [Fact]
    public async Task ASave_ReplacesTheBank_AndTheWalletsSingleRow()
    {
        ArcadeEconomyRepository sut = await RepositoryAsync();
        await sut.SaveAsync(new ArcadeEconomyState { Coins = 100, Bank = new Dictionary<string, int> { ["shake"] = 1, ["hint"] = 2 } }, _at);

        await sut.SaveAsync(new ArcadeEconomyState { Coins = 30, Bank = new Dictionary<string, int> { ["hint"] = 1, ["shake"] = 0 } }, _at.AddMinutes(1));

        ArcadeEconomyState loaded = (await sut.LoadAsync())!;
        loaded.Coins.Should().Be(30);
        loaded.Bank.Should().BeEquivalentTo(new Dictionary<string, int> { ["hint"] = 1 }, "a used-up stack is gone");
        loaded.Loadout.Should().BeEmpty();
        using Microsoft.Data.Sqlite.SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT COUNT(*) AS Wallets FROM ArcadeWallet").Should().Equal("Wallets=1");
    }

    [Fact]
    public async Task NegativeCoins_AreRefused_BeforeAnythingIsWritten()
    {
        ArcadeEconomyRepository sut = await RepositoryAsync();
        await sut.SaveAsync(new ArcadeEconomyState { Coins = 10 }, _at);

        Func<Task> negative = () => sut.SaveAsync(new ArcadeEconomyState { Coins = -5 }, _at);

        await negative.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await sut.LoadAsync())!.Coins.Should().Be(10);
    }

    [Fact]
    public async Task TheService_StartsANewPlayerWithTheStartingCoins_AndSavesEveryChange()
    {
        ArcadeEconomy economy = ArcadeEconomy.Shipped;
        var service = new ArcadeEconomyService(economy, await RepositoryAsync());
        await service.LoadAsync();
        service.Wallet.Coins.Should().Be(100);

        int earned = await service.AwardLevelAsync(new ArcadeLevelResult { WorldId = "meadow", Level = 1, Score = 2600, Stars = 3 });
        PurchaseResult bought = await service.BuyAsync(new ShopOffer(economy.Get("hint"), 30, IsDeal: false));
        bool taken = await service.TakeAsync("hint");
        bool none = await service.TakeAsync("hint");
        await service.RememberLoadoutAsync(["hint", null, null]);

        var reloaded = new ArcadeEconomyService(economy, await RepositoryAsync());
        await reloaded.LoadAsync();
        (earned, bought.IsBought, taken, none).Should().Be((30, true, true, false));
        reloaded.Wallet.Coins.Should().Be(100);
        (reloaded.Wallet.TotalEarned, reloaded.Wallet.TotalSpent).Should().Be((30L, 30L));
        reloaded.Bank.CountOf("hint").Should().Be(0);
        reloaded.Loadout.Should().Equal("hint", null, null);
    }

    private async Task<ArcadeEconomyRepository> RepositoryAsync()
    {
        BafflewordDatabase database = _file.CreateDatabase();
        _databases.Add(database);
        await database.InitializeAsync();
        return new ArcadeEconomyRepository(database, NullLogger<ArcadeEconomyRepository>.Instance);
    }
}
