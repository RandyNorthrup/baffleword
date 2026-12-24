// <copyright file="ArcadeSlotViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Arcade;

/// <summary>
/// One hot-keyed consumable slot on the Arcade screen: the consumable it holds, how many the bank has, and its key
/// (1 to 3). Using it is a click or its key; it can't be used when it is empty, the bank has none left, or play is held.
/// </summary>
public sealed class ArcadeSlotViewModel : ViewModelBase
{
    private ConsumableDefinition? _consumable;
    private int _count;
    private bool _isAvailable;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeSlotViewModel"/> class.
    /// </summary>
    /// <param name="index">The slot, from 0.</param>
    /// <param name="use">What using the slot does.</param>
    public ArcadeSlotViewModel(int index, Action<ArcadeSlotViewModel> use)
    {
        ArgumentNullException.ThrowIfNull(use);
        Index = index;
        UseCommand = new RelayCommand(() => use(this), () => CanUse);
    }

    /// <summary>Gets the slot, from 0.</summary>
    public int Index { get; }

    /// <summary>Gets the key that uses the slot, such as "1".</summary>
    public string KeyText => (Index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the consumable in the slot, or <see langword="null"/> for an empty slot.</summary>
    public ConsumableDefinition? Consumable
    {
        get
        {
            return _consumable;
        }

        private set
        {
            if (SetProperty(ref _consumable, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(Icon));
                OnPropertyChanged(nameof(Description));
                OnPropertyChanged(nameof(Tooltip));
                OnPropertyChanged(nameof(SpokenName));
                Refresh();
            }
        }
    }

    /// <summary>Gets how many of the slot's consumable the bank holds.</summary>
    public int Count
    {
        get
        {
            return _count;
        }

        private set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(CountText));
                OnPropertyChanged(nameof(SpokenName));
                Refresh();
            }
        }
    }

    /// <summary>Gets a value indicating whether a tool remains in this slot.</summary>
    public bool HasStock => Consumable is not null && Count > 0;

    /// <summary>Gets a value indicating whether the last charge was spent this stage.</summary>
    public bool IsSpent => Consumable is not null && Count == 0;

    /// <summary>Gets the count as shown on the slot's badge, such as "×2".</summary>
    public string CountText => string.Create(CultureInfo.InvariantCulture, $"×{Count}");

    /// <summary>Gets a value indicating whether the slot holds nothing.</summary>
    public bool IsEmpty => Consumable is null;

    /// <summary>Gets the consumable's name, or "Empty".</summary>
    public string Name => Consumable?.Name ?? "Empty";

    /// <summary>Gets the consumable's icon asset name, or the empty slot's.</summary>
    public string Icon => Consumable?.Icon ?? "slot_empty";

    /// <summary>Gets the consumable's one-line description, for the tooltip.</summary>
    public string Description => Consumable?.Description ?? "Buy consumables in the shop between levels.";

    /// <summary>Gets the slot help with its keyboard shortcut.</summary>
    public string Tooltip => IsEmpty ? Description : $"{Description} Shortcut: {KeyText}.";

    /// <summary>Gets the name a screen reader says for the slot.</summary>
    public string SpokenName => Consumable is null
        ? string.Create(CultureInfo.InvariantCulture, $"Slot {Index + 1}: empty")
        : string.Create(CultureInfo.InvariantCulture, $"Slot {Index + 1}: {Consumable.Name}, {Count} left. Key {Index + 1}.");

    /// <summary>Gets a value indicating whether the slot can be used now.</summary>
    public bool CanUse => _isAvailable && Consumable is not null && Count > 0;

    /// <summary>Gets the command that uses the slot.</summary>
    public RelayCommand UseCommand { get; }

    /// <summary>
    /// Fills the slot.
    /// </summary>
    /// <param name="consumable">The consumable, or <see langword="null"/> to empty it.</param>
    /// <param name="count">How many the bank holds.</param>
    public void Fill(ConsumableDefinition? consumable, int count)
    {
        Consumable = consumable;
        Count = consumable is null ? 0 : count;
    }

    /// <summary>
    /// Sets whether play allows using a consumable now (a level is being played and isn't paused).
    /// </summary>
    /// <param name="available">Whether it does.</param>
    public void SetAvailable(bool available)
    {
        if (_isAvailable != available)
        {
            _isAvailable = available;
            Refresh();
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(HasStock));
        OnPropertyChanged(nameof(IsSpent));
        OnPropertyChanged(nameof(CanUse));
        UseCommand.RaiseCanExecuteChanged();
    }
}
