// <copyright file="RankedEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A standings entry.</summary>
/// <param name="Rank">Rank after ties are resolved.</param>
/// <param name="Handle">Public name.</param>
/// <param name="Points">Score.</param>
/// <param name="Words">Scoring words.</param>
/// <param name="Unit">Days for a streak, points for a score.</param>
public sealed record RankedEntry(int Rank, string Handle, int Points, int Words, string? Unit = null)
{
    /// <summary>Gets the displayed result and its unit.</summary>
    public string ValueLabel => (Unit, Points) switch
    {
        ("days", 1) => "1 day",
        ("days", _) => $"{Points:N0} days",
        _ => OnlineProtocol.Points(Points),
    };
}
