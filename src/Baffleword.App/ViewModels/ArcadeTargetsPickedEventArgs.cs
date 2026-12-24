// <copyright file="ArcadeTargetsPickedEventArgs.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// A targeted consumable's tiles are picked: it is to be used with them.
/// </summary>
public sealed class ArcadeTargetsPickedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeTargetsPickedEventArgs"/> class.
    /// </summary>
    /// <param name="consumable">The consumable.</param>
    /// <param name="picks">The squares picked, in order.</param>
    public ArcadeTargetsPickedEventArgs(ConsumableDefinition consumable, IReadOnlyList<TilePosition> picks)
    {
        Consumable = consumable ?? throw new ArgumentNullException(nameof(consumable));
        Picks = picks ?? throw new ArgumentNullException(nameof(picks));
    }

    /// <summary>Gets the consumable.</summary>
    public ConsumableDefinition Consumable { get; }

    /// <summary>Gets the squares picked, in order.</summary>
    public IReadOnlyList<TilePosition> Picks { get; }
}
