// <copyright file="CoinsFlownCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Coins are collected from a tile and fly to a point (the HUD's coin counter): the coin pops off the tile, and as its
/// release frame ends the coins arc to the point one after another.
/// </summary>
/// <param name="From">The on-screen tile the coins come from.</param>
/// <param name="To">The point they fly to.</param>
/// <param name="Coins">How many coins; a few of them are drawn flying.</param>
public sealed record CoinsFlownCommand(FxRect From, FxPoint To, int Coins) : FxCommand
{
    /// <summary>Seconds from launch to landing.</summary>
    public const double FlightSeconds = 0.6;

    /// <summary>Seconds between coins from the same pickup.</summary>
    public const double LaunchStagger = 0.07;

    /// <summary>Maximum visible coins per pickup.</summary>
    public const int MaximumFlights = 5;

    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.CoinsFlown;
}
