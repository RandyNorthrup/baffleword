// <copyright file="FriendEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A friend or pending request.</summary>
/// <param name="Id">Player id.</param>
/// <param name="Handle">Public name.</param>
/// <param name="Accepted">Whether both players accepted.</param>
/// <param name="Requester">Originating player.</param>
/// <param name="Online">Recent presence for accepted friends.</param>
public sealed record FriendEntry(string Id, string Handle, int Accepted, string Requester, int Online);
