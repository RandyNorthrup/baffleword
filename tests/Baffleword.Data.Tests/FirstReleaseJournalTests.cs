// <copyright file="FirstReleaseJournalTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Xunit;

public sealed class FirstReleaseJournalTests
{
    [Fact]
    public async Task ExtraLifeUpdatesQuestDeltasAndRacingClaimsCreditOnceAfterRestart()
    {
        using var profile = new TempDatabase();
        DateOnly day = new(2026, 11, 26);
        PlayerActivity first = new("arcade-seed-a", day, 3, 150, 1, 0, 2);
        PlayerActivity final = first with { Finds = 30, Score = 3000, LongFinds = 10, Spells = 5, Coins = 15, Cleared = true, Thawed = 10 };
        using (BafflewordDatabase db = profile.CreateDatabase())
        {
            await db.InitializeAsync();
            var store = new PlayerJournalStore(db);
            await store.RecordAsync(first);
            await store.RecordAsync(final);
            await store.RecordAsync(final);
            PlayerJournal saved = await store.ReadAsync(day);
            saved.Experience.Should().Be(final.Experience);
            saved.Quests[2].Ready.Should().BeTrue();
            string?[] claims = await Task.WhenAll(store.ClaimAsync(day, saved.Quests[2].Quest.Id), store.ClaimAsync(day, saved.Quests[2].Quest.Id));
            claims.Count(reward => reward is not null).Should().Be(1);
            saved.Level.Should().BeGreaterThan(1);
            (await store.ReadAsync(day.AddDays(1))).Quests.Should().OnlyContain(q => q.Count == 0 && !q.Claimed);
        }

        using BafflewordDatabase reopened = profile.CreateDatabase();
        await reopened.InitializeAsync();
        var journal = new PlayerJournalStore(reopened);
        (await journal.ReadAsync(day)).Quests[2].Claimed.Should().BeTrue();
        var economy = new ArcadeEconomyRepository(reopened, Microsoft.Extensions.Logging.Abstractions.NullLogger<ArcadeEconomyRepository>.Instance);
        ArcadeEconomyState state = (await economy.LoadAsync())!;
        state.Coins.Should().Be(ArcadeCatalog.Default.Economy.StartingCoins + DailyQuest.For(day)[2].Coins);
        state.Bank.Values.Sum().Should().Be(1);
        foreach (WeatherKind weather in Enum.GetValues<WeatherKind>())
        {
            await journal.WitnessWeatherAsync(weather);
        }

        (await journal.WitnessWeatherAsync(WeatherKind.Rainbow)).Should().Be(WeatherKinds.Ids.Count);
    }

    [Fact]
    public async Task KeepsakesCannotBeSpentTwiceAndCraftedTrailsStayOwned()
    {
        using var profile = new TempDatabase();
        ArcadeCosmetic style = ArcadeCosmetic.All.Single(s => s.Id == "dragon-scale");
        using (BafflewordDatabase db = profile.CreateDatabase())
        {
            await db.InitializeAsync();
            var store = new ArcadeRelicStore(db);
            (await store.CraftAsync(style)).Should().BeFalse();
            for (int i = 0; i < style.Cost; i++)
            {
                await store.CollectAsync($"visit-{i}", style.Relic!, 1);
                await store.CollectAsync($"visit-{i}", style.Relic!, 1);
            }

            (await Task.WhenAll(store.CraftAsync(style), store.CraftAsync(style))).Should().OnlyContain(ok => ok);
        }

        using BafflewordDatabase reopened = profile.CreateDatabase();
        await reopened.InitializeAsync();
        var restored = new ArcadeRelicStore(reopened);
        RelicInventory inventory = await restored.InventoryAsync();
        inventory.Owned.Should().ContainSingle().Which.Should().Be(style.Id);
        inventory.Available[style.Relic!].Should().Be(0);
        (await restored.ReadAsync())[style.Relic!].Should().Be(style.Cost);
    }
}
