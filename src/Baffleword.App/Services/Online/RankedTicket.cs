// <copyright file="RankedTicket.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A server-issued competitive board.</summary>
/// <param name="Id">Round identifier.</param>
/// <param name="Style">Tournament, Daily or seeded.</param>
/// <param name="Size">Board width.</param>
/// <param name="Seed">Sixteen hexadecimal digits.</param>
/// <param name="Board">Row-major die faces.</param>
/// <param name="Started">Server start time.</param>
/// <param name="DurationMs">Time limit.</param>
/// <param name="BoardKey">Standings filter.</param>
/// <param name="DictionaryHash">Server dictionary version.</param>
/// <param name="Token">Signed result ticket.</param>
/// <param name="Variant">Letter, Numbers or Cipher display for a shared code.</param>
public sealed record RankedTicket(string Id, string Style, int Size, string Seed, string[] Board, long Started, int DurationMs, string BoardKey, string DictionaryHash, string Token, string? Variant = null)
{
    /// <summary>Gets the competition name used on both the board and its results.</summary>
    public string DisplayName => Style switch
    {
        "tournament" => "Ranked Tournament",
        "daily" => "Ranked Daily",
        "seeded" => "Board-code challenge",
        "Claim" => "Claim match",
        "Race" => "Race match",
        _ => Style,
    };

    /// <inheritdoc/>
    public override string ToString() => $"{Style} {Size}×{Size}";
}
