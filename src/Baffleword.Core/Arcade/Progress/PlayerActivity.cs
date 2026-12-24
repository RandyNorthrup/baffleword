// <copyright file="PlayerActivity.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>A completed board, with its actual progress and an id stable across save retries.</summary>
/// <param name="Id">Unique round or stage id.</param>
/// <param name="Day">Local completion day.</param>
/// <param name="Finds">Scoring traces.</param>
/// <param name="Score">Points scored.</param>
/// <param name="LongFinds">Traces with at least five letters or tiles.</param>
/// <param name="Spells">Actual spell casts.</param>
/// <param name="Coins">Arcade coins earned from the board.</param>
/// <param name="Cleared">Whether the player met the board target.</param>
/// <param name="Thawed">Ice layers removed on the board.</param>
public sealed record PlayerActivity(string Id, DateOnly Day, int Finds, int Score, int LongFinds = 0, int Spells = 0, int Coins = 0, bool Cleared = false, int Thawed = 0)
{
    /// <summary>Gets experience earned by playing the board.</summary>
    public int Experience
    {
        get
        {
            int clearBonus = Cleared ? 20 : 0;
            return Finds <= 0 ? 0 : 10 + (2 * Math.Min(Finds, 100)) + Math.Min(Score / 100, 50) + clearBonus;
        }
    }

    /// <summary>Gets the amount actually contributed to a daily quest.</summary>
    /// <param name="counter">Quest counter.</param>
    /// <returns>The contribution.</returns>
    public int Amount(string counter) => counter switch
    {
        "finds" => Finds,
        "score" => Score,
        "long" => LongFinds,
        "rounds" => Finds > 0 ? 1 : 0,
        "thaw" => Thawed,
        "spells" => Spells,
        "coins" => Coins,
        "cleared" => Cleared ? 1 : 0,
        _ => 0,
    };
}
