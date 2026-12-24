// <copyright file="ArcadeChallenge.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>A reproducible sequence of challenge stages that keeps campaign stars and records separate.</summary>
/// <param name="Mode">Boss Rush or Weekly Gauntlet.</param>
/// <param name="World">The level sequence passed to the normal Arcade run.</param>
/// <param name="Scenes">The source world of each stage.</param>
/// <param name="Seed">The challenge seed.</param>
public sealed record ArcadeChallenge(ArcadeMode Mode, ArcadeWorld World, IReadOnlyList<ArcadeWorld> Scenes, BoardSeed Seed)
{
    /// <summary>Returns one fight per previously cleared world, in campaign order.</summary>
    /// <param name="progress">Saved campaign clears.</param>
    /// <param name="seed">A fresh run's seed.</param>
    /// <returns>The challenge, or null until the first world is cleared.</returns>
    public static ArcadeChallenge? Rush(WorldProgress progress, BoardSeed seed)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArcadeWorld[] worlds = [.. progress.Worlds.Where(w => w.World.IsPlayable && w.LevelsCleared == w.World.Levels.Count && w.World.Levels[^1].Boss is not null).Select(w => w.World)];
        if (worlds.Length == 0)
        {
            return null;
        }

        ArcadeWorld sequence = worlds[0] with
        {
            Id = "boss-rush",
            Name = "Boss Rush",
            Levels = [.. worlds.Select((w, i) => w.Levels[^1] with { Number = i + 1 })],
        };
        return new ArcadeChallenge(ArcadeMode.BossRush, sequence, worlds, seed);
    }

    /// <summary>Deals three stages for one ISO week. Every local player receives the same courses and seed.</summary>
    /// <param name="catalog">Playable campaign.</param>
    /// <param name="day">A UTC date in the selected week.</param>
    /// <returns>The week's challenge.</returns>
    public static ArcadeChallenge Weekly(ArcadeCatalog catalog, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        DateOnly monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        BoardSeed seed = DailySeed.For(monday, GameMode.BigBoard);
        var random = SeededRandomSource.FromSeedAndStream(seed.Value, 0x5745454B);
        ArcadeWorld[] eligible = [.. catalog.Worlds.Where(w => w.Levels.Count >= 10)];
        if (eligible.Length == 0)
        {
            throw new InvalidOperationException("The weekly course needs a playable campaign world.");
        }

        ArcadeWorld source = eligible[random.NextInt(eligible.Length)];
        int[] stops = [2 + random.NextInt(2), 5 + random.NextInt(2), 8 + random.NextInt(2)];
        string id = "weekly-" + monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ArcadeWorld sequence = source with { Id = id, Name = "Weekly Gauntlet", Levels = [.. stops.Select((index, i) => source.Levels[index] with { Number = i + 1 })] };
        return new ArcadeChallenge(ArcadeMode.WeeklyGauntlet, sequence, [source, source, source], seed);
    }
}
