// <copyright file="OnlinePlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A public player.</summary>
/// <param name="Id">Stable player id.</param>
/// <param name="Handle">Public name.</param>
public sealed record OnlinePlayer(string Id, string Handle);
