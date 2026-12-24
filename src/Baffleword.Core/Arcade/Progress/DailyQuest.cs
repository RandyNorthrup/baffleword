// <copyright file="DailyQuest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>One local, seeded daily quest.</summary>
/// <param name="Id">Stable objective identifier.</param>
/// <param name="Title">The action to take.</param>
/// <param name="Counter">The contributing activity.</param>
/// <param name="Target">Amount needed.</param>
/// <param name="Coins">Coin reward.</param>
/// <param name="Gem">Whether it also awards a consumable charge.</param>
public sealed record DailyQuest(string Id, string Title, string Counter, int Target, int Coins, bool Gem = false)
{
    private static readonly DailyQuest[][] _pools =
    [
        [new("find-12", "Make 12 scoring traces", "finds", 12, 18), new("score-400", "Score 400 points", "score", 400, 18), new("find-16", "Make 16 scoring traces", "finds", 16, 20)],
        [new("long-3", "Find 3 traces of five or more", "long", 3, 25), new("rounds-2", "Finish 2 boards with a score", "rounds", 2, 25), new("long-5", "Find 5 traces of five or more", "long", 5, 28)],
        [new("spell-2", "Cast 2 Arcade spell-words", "spells", 2, 30, true), new("coins-8", "Collect 8 coins from Arcade tiles or visitors", "coins", 8, 30, true), new("clear-1", "Clear a board target", "cleared", 1, 30, true), new("thaw-10", "Thaw 10 layers of ice", "thaw", 10, 35, true)],
    ];

    /// <summary>Deals three distinct objectives for a local calendar date.</summary>
    /// <param name="day">Local day.</param>
    /// <returns>The day's quests.</returns>
    public static IReadOnlyList<DailyQuest> For(DateOnly day) =>
        [_pools[0][day.DayNumber % _pools[0].Length], _pools[1][((day.DayNumber / 3) + day.DayNumber) % _pools[1].Length], _pools[2][((day.DayNumber / 9) + day.DayNumber) % _pools[2].Length]];
}
