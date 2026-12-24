// <copyright file="OnlineContactChoice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>A player shown in the friends list.</summary>
/// <param name="Handle">Their unique public name.</param>
/// <param name="Status">Friendship or presence label.</param>
/// <param name="Accepted">Whether private conversation is available.</param>
/// <param name="Incoming">Whether the player sent the current user a request.</param>
/// <param name="Blocked">Whether this contact has been blocked.</param>
public sealed record OnlineContactChoice(string Handle, string Status, bool Accepted, bool Incoming, bool Blocked);
