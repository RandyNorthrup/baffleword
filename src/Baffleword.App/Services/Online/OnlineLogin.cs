// <copyright file="OnlineLogin.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A device session. Credentials are kept out of logs.</summary>
/// <param name="Player">Signed-in player.</param>
/// <param name="Access">Short-lived access token.</param>
/// <param name="Expires">Unix expiry in milliseconds.</param>
/// <param name="Refresh">Rotating refresh credential.</param>
public sealed record OnlineLogin(OnlinePlayer Player, string Access, long Expires, string Refresh)
{
    /// <inheritdoc/>
    public override string ToString() => Player.Handle;
}
