// <copyright file="LoadoutViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.App.Navigation;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>Edits the three keyboard or pointer slots without spending a bank charge.</summary>
public sealed class LoadoutViewModel : ViewModelBase, IEscapeHandler, IFlushesOnExit
{
    private readonly IArcadeEconomyService _economy;
    private IReadOnlyList<string?> _equipped = [];
    private int _selected;
    private bool _working;
    private Task _write = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="LoadoutViewModel"/> class.</summary>
    /// <param name="economy">Local bank and remembered slots.</param>
    /// <param name="navigation">Return to the shop or hub.</param>
    public LoadoutViewModel(IArcadeEconomyService economy, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        _economy = economy;
        BackCommand = new RelayCommand(() =>
        {
            if (!_working && !navigation.GoBack())
            {
                navigation.NavigateTo<ArcadeHubViewModel>();
            }
        });
        Initialization = LoadAsync();
    }

    /// <summary>Gets the bank read.</summary>
    public Task Initialization { get; }

    /// <summary>Gets the three hotkey slots.</summary>
    public IReadOnlyList<LoadoutChoice> Slots { get; private set; } = [];

    /// <summary>Gets the items actually in the bank.</summary>
    public IReadOnlyList<LoadoutChoice> Items { get; private set; } = [];

    /// <summary>Gets the destination of the next assignment.</summary>
    public string Instruction => Feedback.Length > 0 ? Feedback : $"Choose a bank item for slot {_selected + 1}.";

    /// <summary>Gets feedback after an assignment.</summary>
    public string Feedback { get; private set; } = string.Empty;

    /// <summary>Gets the return action.</summary>
    public RelayCommand BackCommand { get; }

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <inheritdoc/>
    public Task FlushForExitAsync() => _write;

    private async Task LoadAsync()
    {
        try
        {
            await _economy.LoadAsync().ConfigureAwait(true);
            _equipped = ConsumableLoadout.Fill(_economy.Loadout, _economy.Bank, _economy.Economy);
            Items = [
                .. _economy.Economy.Consumables.Where(item => _economy.Bank.CountOf(item.Id) > 0).Select(item =>
                    new LoadoutChoice(item.Name, item.Icon, $"×{_economy.Bank.CountOf(item.Id)}", item.Description, false, new RelayCommand(() => _write = AssignAsync(item))))
            ];
            Present();
        }
        catch (SqliteException)
        {
            Feedback = "Your bank couldn't be read.";
            OnPropertyChanged(nameof(Feedback));
            OnPropertyChanged(nameof(Instruction));
        }
    }

    private void Present()
    {
        var slots = new List<LoadoutChoice>();
        for (int i = 0; i < _equipped.Count; i++)
        {
            int index = i;
            ConsumableDefinition? item = _equipped[i] is { } id && _economy.Economy.TryFind(id, out var found) ? found : null;
            slots.Add(new LoadoutChoice(item?.Name ?? "Empty", item?.Icon ?? "slot_empty", $"Slot {i + 1}", item?.Description ?? "Choose an item from your bank.", _selected == i, new RelayCommand(() => Select(index))));
        }

        Slots = slots;
        OnPropertyChanged(string.Empty);
    }

    private void Select(int index)
    {
        if (!_working && index != _selected)
        {
            _selected = index;
            Feedback = string.Empty;
            Present();
        }
    }

    private async Task AssignAsync(ConsumableDefinition item)
    {
        if (_working || _equipped.Count == 0 || _economy.Bank.CountOf(item.Id) == 0)
        {
            return;
        }

        _working = true;
        try
        {
            string?[] next = [.. _equipped];
            int previous = Array.IndexOf(next, item.Id);
            if (previous >= 0)
            {
                next[previous] = next[_selected];
            }

            next[_selected] = item.Id;
            await _economy.RememberLoadoutAsync(next).ConfigureAwait(true);
            _equipped = next;
            Feedback = $"{item.Name} equipped in slot {_selected + 1}.";
            Present();
        }
        catch (SqliteException)
        {
            Feedback = "Your loadout couldn't be saved. Try again.";
            OnPropertyChanged(nameof(Feedback));
            OnPropertyChanged(nameof(Instruction));
        }
        finally
        {
            _working = false;
        }
    }
}
