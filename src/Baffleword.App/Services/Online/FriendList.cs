// <copyright file="FriendList.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>The signed-in player's social list.</summary>
/// <param name="Friends">Friends and requests.</param>
/// <param name="Blocked">Blocked players.</param>
public sealed record FriendList(IReadOnlyList<FriendEntry> Friends, IReadOnlyList<OnlinePlayer> Blocked);
