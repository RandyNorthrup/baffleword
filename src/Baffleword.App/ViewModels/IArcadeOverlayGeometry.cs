// <copyright file="IArcadeOverlayGeometry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;
using Baffleword.Fx;

/// <summary>
/// Where things are on the Arcade screen in the arcade overlay layer's coordinates, for the effects the game screen
/// plays there (a Gold tile's burst, a wildcard's reveal, coins flying to the counter). The view provides it, since
/// only the view knows its layout.
/// </summary>
public interface IArcadeOverlayGeometry
{
    /// <summary>Gets the coin counter's center, or <see langword="null"/> before the screen is laid out.</summary>
    FxPoint? CoinCounter { get; }

    /// <summary>
    /// Gets the HUD's clock, in the arcade overlay's coordinates, for the clock's effects (Slow-mo's ripple, Clock
    /// Freeze's frost, +15 s's burst); <see langword="null"/> before the screen is laid out.
    /// </summary>
    FxRect? ClockRect => null;

    /// <summary>
    /// Gets a board square's rectangle.
    /// </summary>
    /// <param name="square">The square.</param>
    /// <returns>Its rectangle, or <see langword="null"/> before the screen is laid out.</returns>
    FxRect? TileRect(TilePosition square);
}
