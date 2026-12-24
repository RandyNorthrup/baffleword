// <copyright file="RankedArcadeTicket.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A competitive Arcade recording reservation.</summary>
/// <param name="Id">Unique run id.</param>
/// <param name="Kind">Weekly or Endless.</param>
/// <param name="Seed">Server seed in hexadecimal.</param>
/// <param name="Week">UTC week for a fixed course.</param>
/// <param name="Started">Server start time.</param>
/// <param name="Rules">Simulation version.</param>
/// <param name="Token">Private submission credential.</param>
public sealed record RankedArcadeTicket(string Id, string Kind, string Seed, string? Week, long Started, string Rules, string Token)
{
    /// <inheritdoc/>
    public override string ToString() => Kind;
}
