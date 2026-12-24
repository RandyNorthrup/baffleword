// <copyright file="OnlineProtocol.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>Wire records shared with the ranked game service.</summary>
public static class OnlineProtocol
{
    /// <summary>The version of the online play notice.</summary>
    public const string Consent = "online-2026-11";

    /// <summary>SHA-256 of the installed competitive word list.</summary>
    public const string DictionaryHash = "ae53fdba5afda20aa6425ba91bd0d0f35549b4c318ae4edc0a0dd9b0c5108e66";

    /// <summary>Formats a score for a player-facing receipt or standings entry.</summary>
    /// <param name="count">Verified score.</param>
    /// <returns>The score with its unit.</returns>
    public static string Points(int count) => count == 1 ? "1 point" : $"{count:N0} points";
}
