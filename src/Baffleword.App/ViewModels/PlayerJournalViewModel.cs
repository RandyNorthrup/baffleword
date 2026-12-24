// <copyright file="PlayerJournalViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.App.Navigation;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>Lifetime player level and the three daily quests.</summary>
public sealed class PlayerJournalViewModel : ViewModelBase, IEscapeHandler, IPausesWhenInactive, IFlushesOnExit
{
    private readonly IPlayerJournalStore _store;
    private readonly IArcadeEconomyService _economy;
    private readonly TimeProvider _clock;
    private DateOnly _day;
    private bool _working;
    private Task _claimWork = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="PlayerJournalViewModel"/> class.</summary>
    /// <param name="store">Player activity and quest ledger.</param>
    /// <param name="economy">Live wallet and bank.</param>
    /// <param name="clock">Local day.</param>
    /// <param name="navigation">Return navigation.</param>
    public PlayerJournalViewModel(IPlayerJournalStore store, IArcadeEconomyService economy, TimeProvider clock, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        _store = store;
        _economy = economy;
        _clock = clock;
        BackCommand = new RelayCommand(() =>
        {
            if (!navigation.GoBack())
            {
                navigation.NavigateTo<ArcadeHubViewModel>();
            }

            if (navigation.CurrentViewModel is ArcadeHubViewModel hub)
            {
                hub.RefreshWallet();
            }
        });
        Initialization = LoadAsync();
    }

    /// <summary>Gets the first read of this profile.</summary>
    public Task Initialization { get; }

    /// <summary>Gets the return command.</summary>
    public RelayCommand BackCommand { get; }

    /// <summary>Gets the player level label.</summary>
    public string Level { get; private set; } = string.Empty;

    /// <summary>Gets the next XP milestone.</summary>
    public string Experience { get; private set; } = string.Empty;

    /// <summary>Gets progress through the current level.</summary>
    public double Share { get; private set; }

    /// <summary>Gets the date these objectives belong to.</summary>
    public string Date => _day.ToString("D", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Gets the three daily goals.</summary>
    public IReadOnlyList<QuestCardViewModel> Quests { get; private set; } = [];

    /// <summary>Gets the last claim or error.</summary>
    public string Feedback { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <inheritdoc/>
    public bool PauseWhenInactive() => false;

    /// <inheritdoc/>
    public void WindowActivated()
    {
        if (!_working && _day != Today())
        {
            _ = LoadAsync();
        }
    }

    /// <inheritdoc/>
    public Task FlushForExitAsync() => _claimWork;

    private DateOnly Today() => DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);

    private async Task LoadAsync()
    {
        try
        {
            _day = Today();
            PlayerJournal journal = await _store.ReadAsync(_day).ConfigureAwait(true);
            Level = $"Player Level {journal.Level}";
            Experience = $"{journal.Experience:N0} XP · level {journal.Level + 1} at {journal.NextLevel:N0} XP";
            Share = (journal.Experience - journal.LevelStart) / (double)(journal.NextLevel - journal.LevelStart);
            Quests = [.. journal.Quests.Select(q => new QuestCardViewModel(q, id => _claimWork = ClaimAsync(id)))];
        }
        catch (SqliteException)
        {
            Feedback = "Your player record couldn't be read.";
        }

        OnPropertyChanged(string.Empty);
    }

    private async Task ClaimAsync(string id)
    {
        if (_working)
        {
            return;
        }

        _working = true;
        try
        {
            if (_day == Today())
            {
                // The reward is added to the saved wallet, so coins no save has written yet are written first.
                await _economy.SaveAsync().ConfigureAwait(true);
                Feedback = await _store.ClaimAsync(_day, id).ConfigureAwait(true) ?? "This reward has already been collected.";
                await _economy.LoadAsync().ConfigureAwait(true);
            }
            else
            {
                Feedback = "Today's new quests are ready.";
            }

            await LoadAsync().ConfigureAwait(true);
        }
        catch (SqliteException)
        {
            Feedback = "The reward couldn't be saved. Try again.";
            OnPropertyChanged(nameof(Feedback));
        }
        finally
        {
            _working = false;
        }
    }
}
