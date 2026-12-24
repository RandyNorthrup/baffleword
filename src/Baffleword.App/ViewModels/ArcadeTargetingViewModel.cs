// <copyright file="ArcadeTargetingViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Arcade;

/// <summary>
/// Picking the tiles of a targeted consumable (Wild, Swap, Hammer and Lightning Rod) on the game screen: the tiles it can
/// take are lit, the player picks with the pointer as tracing is done (a second click on a pick lets it go), and the
/// consumable is used as soon as it has all it takes, or, for a Lightning Rod with 2 or 3, when the player says Done.
/// Escape or a right click cancels and keeps the consumable; the clock keeps running, so the lit tiles follow the board.
/// A pick is a tile, not a square: when the board moves it (a board turn, a cascade), the pick moves with it, and it is
/// let go when the tile is gone or the consumable can no longer take it.
/// </summary>
public sealed class ArcadeTargetingViewModel : ViewModelBase
{
    /// <summary>The hint how to cancel, for the prompt.</summary>
    public const string CancelHint = "Esc or a right click cancels and keeps it";

    private readonly List<int> _picked = [];
    private Dictionary<int, TilePosition> _squares = [];
    private Dictionary<TilePosition, int> _tiles = [];
    private ConsumableDefinition? _consumable;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeTargetingViewModel"/> class.
    /// </summary>
    public ArcadeTargetingViewModel()
    {
        ConfirmCommand = new RelayCommand(Confirm, () => CanConfirm);
        CancelCommand = new RelayCommand(Cancel, () => IsActive);
    }

    /// <summary>Raised when the picks are complete, or confirmed: the consumable is to be used with them.</summary>
    public event EventHandler<ArcadeTargetsPickedEventArgs>? Confirmed;

    /// <summary>Raised when the player cancels: the consumable is kept.</summary>
    public event EventHandler? Canceled;

    /// <summary>Gets the consumable being targeted, or <see langword="null"/> when nothing is.</summary>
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
                OnPropertyChanged(nameof(IsActive));
                OnPropertyChanged(nameof(Prompt));
                OnPropertyChanged(nameof(Icon));
                OnPropertyChanged(nameof(IsMultiple));
                CancelCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether a consumable is being targeted.</summary>
    public bool IsActive => Consumable is not null;

    /// <summary>Gets the consumable's icon, for the prompt.</summary>
    public string? Icon => Consumable?.Icon;

    /// <summary>Gets a value indicating whether the consumable takes a choice of how many tiles (a Lightning Rod), so Done shows.</summary>
    public bool IsMultiple => Consumable is { } consumable && ConsumableTarget.PicksOf(consumable.Kind) is var (fewest, most) && most > fewest;

    /// <summary>Gets what the player picks, and how to cancel.</summary>
    public string Prompt => Consumable?.Kind switch
    {
        ConsumableKind.Wild => "Wild: pick a plain tile to make it a wildcard",
        ConsumableKind.Swap => _picked.Count == 0 ? "Swap: pick the first of two tiles" : "Swap: pick the tile to swap it with",
        ConsumableKind.Hammer => "Hammer: pick an Ash or frozen tile to smash",
        ConsumableKind.LightningRod => string.Create(CultureInfo.InvariantCulture, $"Lightning Rod: pick 2 to 4 tiles for the next storm ({_picked.Count} picked)"),
        null => string.Empty,
        _ => "Pick its tiles",
    };

    /// <summary>Gets a value indicating whether enough tiles are picked to use it (Done).</summary>
    public bool CanConfirm => Consumable is { } consumable && _picked.Count >= ConsumableTarget.PicksOf(consumable.Kind).Fewest;

    /// <summary>Gets the command that uses the consumable with the tiles picked so far (Done).</summary>
    public RelayCommand ConfirmCommand { get; }

    /// <summary>Gets the command that cancels and keeps the consumable.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>Lists the squares the picked tiles stand on now, in the order they were picked.</summary>
    /// <returns>The squares.</returns>
    public TilePosition[] PickedSquares() => [.. _picked.Select(id => _squares[id])];

    /// <summary>
    /// Gets a value indicating whether the consumable can take a square now.
    /// </summary>
    /// <param name="square">The square.</param>
    /// <returns><see langword="true"/> when it is lit to pick.</returns>
    public bool CanTake(TilePosition square) => _tiles.ContainsKey(square);

    /// <summary>
    /// Gets a value indicating whether a square is picked.
    /// </summary>
    /// <param name="square">The square.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool IsPicked(TilePosition square) => _tiles.TryGetValue(square, out int id) && _picked.Contains(id);

    /// <summary>
    /// Starts targeting a consumable over the tiles it can take.
    /// </summary>
    /// <param name="consumable">The consumable.</param>
    /// <param name="candidates">The tiles it can take now, each on its square.</param>
    public void Begin(ConsumableDefinition consumable, IReadOnlyCollection<ArcadeTarget> candidates)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        ArgumentNullException.ThrowIfNull(candidates);
        _picked.Clear();
        Take(candidates);
        Consumable = consumable;
        Changed();
    }

    /// <summary>
    /// Follows the board: the tiles the consumable can take now, each on its square. A pick moves with its tile, and is
    /// let go when the tile is gone or the consumable can no longer take it.
    /// </summary>
    /// <param name="candidates">The tiles it can take now, each on its square.</param>
    public void Follow(IReadOnlyCollection<ArcadeTarget> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (!IsActive)
        {
            return;
        }

        Take(candidates);
        _picked.RemoveAll(id => !_squares.ContainsKey(id));
        Changed();
    }

    /// <summary>
    /// Picks a square, or lets a pick go when it is picked already. With all the consumable takes, it is used at once.
    /// </summary>
    /// <param name="square">The square.</param>
    /// <returns><see langword="true"/> when the square was one the consumable can take.</returns>
    public bool Pick(TilePosition square)
    {
        if (Consumable is not { } consumable || !_tiles.TryGetValue(square, out int id))
        {
            return false;
        }

        if (!_picked.Remove(id))
        {
            _picked.Add(id);
        }

        Changed();
        if (_picked.Count >= ConsumableTarget.PicksOf(consumable.Kind).Most)
        {
            Confirm();
        }

        return true;
    }

    /// <summary>Uses the consumable with the tiles picked, when enough are.</summary>
    public void Confirm()
    {
        if (!CanConfirm || Consumable is not { } consumable)
        {
            return;
        }

        TilePosition[] picks = PickedSquares();
        Stop();
        Confirmed?.Invoke(this, new ArcadeTargetsPickedEventArgs(consumable, picks));
    }

    /// <summary>Cancels and keeps the consumable.</summary>
    public void Cancel()
    {
        if (!IsActive)
        {
            return;
        }

        Stop();
        Canceled?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Stops targeting without a word (a level ending, a new level).</summary>
    public void Stop()
    {
        _picked.Clear();
        _squares = [];
        _tiles = [];
        Consumable = null;
        Changed();
    }

    // The tiles it can take, by id and by square.
    private void Take(IReadOnlyCollection<ArcadeTarget> candidates)
    {
        _squares = candidates.ToDictionary(target => target.TileId, target => target.Square);
        _tiles = candidates.ToDictionary(target => target.Square, target => target.TileId);
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(Prompt));
        OnPropertyChanged(nameof(CanConfirm));
        ConfirmCommand.RaiseCanExecuteChanged();
    }
}
