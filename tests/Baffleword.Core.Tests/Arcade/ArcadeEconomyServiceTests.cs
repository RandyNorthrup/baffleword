// <copyright file="ArcadeEconomyServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The economy's saves and loads never overlap, and an unsaved change is never lost.
/// A Gem's charge is saved without the word waiting for it, so while that write is still under way: a consumable
/// taken or coins awarded must not let the older snapshot land last; a reload (the hub's, after a quit) must not throw
/// the charge away; a write that fails is tried again in its turn, and one that fails twice is reported as failed and
/// keeps the change in memory, where a reload leaves it until a later save writes it; and shutting the economy down
/// lets every save in flight finish.
/// </summary>
public sealed class ArcadeEconomyServiceTests
{
    // The economy over a test store, as the game's container holds it: by its interface, never disposed mid-save.
    private static readonly Func<IArcadeEconomyRepository, IArcadeEconomyService> _economy =
        store => new ArcadeEconomyService(ArcadeEconomy.Shipped, store);

    [Fact]
    public async Task AConsumableTaken_WhileAGemsSaveIsStillWriting_IsTheStateThatStays()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100, Bank = Bank(("hint", 1)) });
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        economy.TryCharge(0d).Should().NotBeNull("the Gem charges the bank");

        store.HoldNextWrite();
        Task gemSave = economy.SaveAsync();
        Task<bool> take = economy.TakeAsync("hint");
        store.Release();
        await gemSave;

        (await take).Should().BeTrue();
        store.State!.Bank.Should().BeEquivalentTo(economy.Bank.Counts, "the save that lands last carries the live bank");
        store.State.Bank.Should().NotContainKey("hint", "the Hint was taken after the Gem's snapshot");
    }

    [Fact]
    public async Task CoinsAwarded_WhileAGemsSaveIsStillWriting_AreTheStateThatStays()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100 });
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        economy.TryCharge(0d).Should().NotBeNull();

        store.HoldNextWrite();
        Task gemSave = economy.SaveAsync();
        Task<int> award = economy.AwardLevelAsync(new ArcadeLevelResult { WorldId = "meadow", Level = 1, Score = 5000, Stars = 3 });
        store.Release();
        await gemSave;

        (await award).Should().BePositive();
        (store.State!.Coins, store.State.TotalEarned).Should().Be((economy.Wallet.Coins, economy.Wallet.TotalEarned), "the level's coins are not lost to the older write");
        store.State.Bank.Should().BeEquivalentTo(economy.Bank.Counts);
    }

    [Fact]
    public async Task AReload_WhileAGemsSaveIsStillWriting_KeepsTheCharge()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100 });
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        string charged = economy.TryCharge(0d)!;

        store.HoldNextWrite();
        Task gemSave = economy.SaveAsync();
        Task reload = economy.LoadAsync();
        store.Release();
        await gemSave;
        await reload;

        economy.Bank.CountOf(charged).Should().Be(1, "the reload waited for the Gem's save, so it read the charge back");
        store.State!.Bank.Should().ContainKey(charged);
    }

    [Fact]
    public async Task AWriteThatFailsOnce_IsWrittenAgainInItsTurn()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100 }) { FailingWrites = 1 };
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        string charged = economy.TryCharge(0d)!;

        Func<Task> save = economy.SaveAsync;

        await save.Should().NotThrowAsync("a write that fails once is tried again in its turn");
        store.State!.Bank.Should().ContainKey(charged);
    }

    [Fact]
    public async Task AWriteThatFailsTwice_IsReportedAsFailed_AndAReloadKeepsTheUnsavedChargeForTheNextSave()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100 }) { FailingWrites = 2 };
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        string charged = economy.TryCharge(0d)!;

        Func<Task> save = economy.SaveAsync;

        await save.Should().ThrowAsync<IOException>("a save that never landed isn't reported as done");
        await economy.LoadAsync();
        economy.Bank.CountOf(charged).Should().Be(1, "a reload never runs over an unsaved charge");
        store.FailingWrites = 0;
        await economy.SaveAsync();
        store.State!.Bank.Should().ContainKey(charged, "the next save writes it");
    }

    [Fact]
    public async Task ShuttingTheEconomyDown_WhileASaveIsWriting_LetsThatSaveAndTheNextFinish()
    {
        var store = new TestStore(new ArcadeEconomyState { Coins = 100 });
        IArcadeEconomyService economy = _economy(store);
        await economy.LoadAsync();
        economy.TryCharge(0d);

        store.HoldNextWrite();
        Task first = economy.SaveAsync();
        Task second = economy.TakeAsync("hint");
        (economy as IDisposable)?.Dispose();
        store.Release();
        Func<Task> both = () => Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));

        await both.Should().NotThrowAsync("neither the save in flight nor the one waiting for it may fail or hang at shutdown");
        store.State!.Bank.Should().BeEquivalentTo(economy.Bank.Counts);
    }

    private static Dictionary<string, int> Bank(params (string Id, int Count)[] stacks) =>
        stacks.ToDictionary(stack => stack.Id, stack => stack.Count, StringComparer.Ordinal);

    // A store whose next write can be held open until the test releases it, and whose writes can fail. A write lands
    // (its state is stored) only as it completes, as a database's commit does.
    private sealed class TestStore(ArcadeEconomyState initial) : IArcadeEconomyRepository
    {
        private TaskCompletionSource? _next;
        private TaskCompletionSource? _held;

        public ArcadeEconomyState? State { get; private set; } = initial;

        public int FailingWrites { get; set; }

        public Task<ArcadeEconomyState?> LoadAsync() => Task.FromResult(State);

        public async Task SaveAsync(ArcadeEconomyState state, DateTime savedAtUtc)
        {
            if (_next is { } gate)
            {
                _next = null;
                _held = gate;
                await gate.Task.ConfigureAwait(false);
            }

            if (FailingWrites > 0)
            {
                FailingWrites--;
                throw new IOException("The disk is full.");
            }

            State = state;
        }

        public void HoldNextWrite() => _next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => (_held ?? throw new InvalidOperationException("No write is held.")).SetResult();
    }
}
