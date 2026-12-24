// <copyright file="MatchMove.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A verified move on a shared board.</summary>
/// <param name="Accepted">Whether it scored.</param>
/// <param name="Word">Reconstructed spelling.</param>
/// <param name="Match">Latest scores.</param>
public sealed record MatchMove(bool Accepted, string Word, MatchState Match);
