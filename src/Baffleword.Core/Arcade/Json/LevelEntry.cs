// <copyright file="LevelEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of one level.
/// </summary>
internal sealed record LevelEntry
{
    /// <summary>Gets the visitor scheduled for this stage, or null.</summary>
    public string? Visitor { get; init; }

    /// <summary>Gets a value indicating whether a helpful sloth can arrive during this encounter.</summary>
    public bool SlothAssist { get; init; }

    /// <summary>Gets the optional bonus goal for this stage.</summary>
    public string? Goal { get; init; }

    /// <summary>Gets the level's number in its world.</summary>
    public int Number { get; init; }

    /// <summary>Gets the board's name.</summary>
    public string? Board { get; init; }

    /// <summary>Gets the timer in seconds.</summary>
    public double Seconds { get; init; }

    /// <summary>Gets the one-, two- and three-star scores.</summary>
    public IReadOnlyList<int>? Stars { get; init; }

    /// <summary>Gets the fewest words a board must hold.</summary>
    public int MinimumWords { get; init; }

    /// <summary>Gets the tile modifiers that appear.</summary>
    public IReadOnlyList<SpawnEntry>? Spawns { get; init; }

    /// <summary>Gets the level's weather.</summary>
    public IReadOnlyList<WeatherEntry>? Weather { get; init; }

    /// <summary>Gets the id of the boss a boss level brings (a world's last level), or <see langword="null"/>.</summary>
    public string? Boss { get; init; }

    /// <summary>Gets a boss level's star times: the seconds left on its timer that earn one, two and three stars.</summary>
    public IReadOnlyList<double>? StarTimes { get; init; }
}
