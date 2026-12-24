// <copyright file="ArcadeEconomyService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The player's Arcade economy over an <see cref="IArcadeEconomyRepository"/>: it loads once, and every change (coins
/// earned, a purchase, a consumable taken, the loadout) is saved before the call completes. A new player starts with
/// <see cref="ArcadeEconomy.StartingCoins"/> and an empty bank.
/// </summary>
/// <remarks>
/// <para>
/// Loads and saves take turns, in the order they are called: each save takes its snapshot only when its turn comes, so
/// the write that lands last always carries the latest state, even when a save that nobody waits for (a Gem's charge)
/// is still being written as another starts; and a load waits for the saves called before it.
/// </para>
/// <para>
/// A write that fails is tried once more in its turn; one that fails again is reported (the save throws) and its change
/// stays in memory. Until a later save writes it, a load keeps the memory as it is rather than read over the unsaved
/// change.
/// </para>
/// </remarks>
public sealed class ArcadeEconomyService : IArcadeEconomyService
{
    private readonly IArcadeEconomyRepository _repository;
    private readonly TimeProvider _time;
    private readonly object _turnGate = new();
    private Task _lastTurn = Task.CompletedTask;
    private IReadOnlyList<string?> _loadout = [];

    // Every change in memory moves the version on; a save records the version its snapshot holds once it lands.
    private int _version;
    private int _savedVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeEconomyService"/> class.
    /// </summary>
    /// <param name="economy">The economy's rules and prices.</param>
    /// <param name="repository">Where the economy is saved.</param>
    /// <param name="timeProvider">The clock save times come from; the system clock when <see langword="null"/>.</param>
    public ArcadeEconomyService(ArcadeEconomy economy, IArcadeEconomyRepository repository, TimeProvider? timeProvider = null)
    {
        Economy = economy ?? throw new ArgumentNullException(nameof(economy));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _time = timeProvider ?? TimeProvider.System;
        Wallet = new CoinWallet(economy.StartingCoins);
        Bank = new ConsumableBank(economy.StackCap);
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public ArcadeEconomy Economy { get; }

    /// <inheritdoc/>
    public CoinWallet Wallet { get; private set; }

    /// <inheritdoc/>
    public ConsumableBank Bank { get; private set; }

    /// <inheritdoc/>
    public IReadOnlyList<string?> Loadout => _loadout;

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        TaskCompletionSource myTurn = await TakeTurnAsync().ConfigureAwait(true);
        try
        {
            // A change no save has written yet (a write that failed) stays: the stored state is older than memory.
            if (_version == _savedVersion)
            {
                ArcadeEconomyState? state = await _repository.LoadAsync().ConfigureAwait(true);
                if (state is null)
                {
                    Wallet = new CoinWallet(Economy.StartingCoins);
                    Bank = new ConsumableBank(Economy.StackCap);
                    _loadout = [];
                }
                else
                {
                    Wallet = new CoinWallet(Math.Max(0, state.Coins), Math.Max(0, state.TotalEarned), Math.Max(0, state.TotalSpent));
                    Bank = new ConsumableBank(Economy.StackCap, state.Bank.Where(pair => Economy.TryFind(pair.Key, out _) && pair.Value > 0));
                    _loadout = state.Loadout;
                }
            }
        }
        finally
        {
            myTurn.SetResult();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public async Task<int> AwardLevelAsync(ArcadeLevelResult result)
    {
        int coins = Economy.CoinsForLevel(result);
        if (result.FirstBossDefeat && Economy.ExtraLife is { } life)
        {
            // A boss's first defeat adds its Extra Lives to the bank (saved with the coins), as far as the stack holds.
            for (int i = 0; i < Economy.BossLootExtraLives && Bank.TryAdd(life.Id); i++)
            {
                _version++;
            }
        }

        await EarnAsync(coins).ConfigureAwait(false);
        return coins;
    }

    /// <inheritdoc/>
    public async Task<int> AwardEndlessAsync(int score, int modifierCoins)
    {
        int coins = Economy.CoinsForEndless(score, modifierCoins);
        await EarnAsync(coins).ConfigureAwait(false);
        return coins;
    }

    /// <inheritdoc/>
    public async Task<PurchaseResult> BuyAsync(ShopOffer offer)
    {
        PurchaseResult result = ArcadeShop.Buy(offer, Wallet, Bank);
        if (result.IsBought)
        {
            _version++;
            await SaveAsync().ConfigureAwait(false);
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<bool> TakeAsync(string consumableId)
    {
        if (!Bank.TryTake(consumableId))
        {
            return false;
        }

        _version++;
        await SaveAsync().ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public string? TryCharge(double draw)
    {
        string? id = GemCharge.Pick(Economy, Bank, draw);
        if (id is null || !Bank.TryAdd(id))
        {
            return null;
        }

        _version++;
        return id;
    }

    /// <inheritdoc/>
    public async Task RememberLoadoutAsync(IReadOnlyList<string?> loadout)
    {
        ArgumentNullException.ThrowIfNull(loadout);
        _loadout = [.. loadout];
        _version++;
        await SaveAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveAsync()
    {
        // The turn resumes on the caller's context (the UI thread in the game), where the wallet and bank change, so the
        // snapshot is read there, after every save before it has been written.
        TaskCompletionSource myTurn = await TakeTurnAsync().ConfigureAwait(true);
        try
        {
            int version = _version;
            var state = new ArcadeEconomyState
            {
                Coins = Wallet.Coins,
                TotalEarned = Wallet.TotalEarned,
                TotalSpent = Wallet.TotalSpent,
                Bank = new Dictionary<string, int>(Bank.Counts, StringComparer.Ordinal),
                Loadout = _loadout,
            };
            DateTime savedAt = _time.GetUtcNow().UtcDateTime;
            try
            {
                await _repository.SaveAsync(state, savedAt).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Once more, still in this turn; a second failure is the caller's to report.
                await _repository.SaveAsync(state, savedAt).ConfigureAwait(true);
            }

            _savedVersion = Math.Max(_savedVersion, version);
        }
        finally
        {
            myTurn.SetResult();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task EarnAsync(int coins)
    {
        if (coins <= 0)
        {
            return;
        }

        Wallet.Earn(coins);
        _version++;
        await SaveAsync().ConfigureAwait(false);
    }

    // Queues a turn behind the last one taken and waits for that one to end; the caller ends its own turn (SetResult)
    // in a finally. Turns run in the order they are taken, one at a time, and hold nothing that needs disposing.
    private async Task<TaskCompletionSource> TakeTurnAsync()
    {
        var turn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task before;
        lock (_turnGate)
        {
            before = _lastTurn;
            _lastTurn = turn.Task;
        }

        await before.ConfigureAwait(true);
        return turn;
    }
}
