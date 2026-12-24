// <copyright file="ArcadeMechanics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The mechanics a level or Endless wave can bring the player, by id: the tiles its spawn table places, the tiles they
/// leave behind (lava's Ash), its weather events and the tiles those place (a Blizzard's ice, an Eruption's lava, a
/// Thunderstorm's lightning, Golden Hour's Coins). Intro cards and sprite packs are chosen from these.
/// </summary>
public static class ArcadeMechanics
{
    /// <summary>
    /// Gets the mechanics of a spawn table and a weather schedule, each once, in the order the player meets them: the
    /// table's tiles first, each followed by what it leaves, then each event followed by the tiles it places.
    /// </summary>
    /// <param name="spawns">The spawn table.</param>
    /// <param name="weather">The weather schedule.</param>
    /// <returns>The mechanics' ids.</returns>
    public static IReadOnlyList<string> Of(IEnumerable<ModifierSpawn> spawns, IEnumerable<WeatherSchedule> weather)
    {
        ArgumentNullException.ThrowIfNull(spawns);
        ArgumentNullException.ThrowIfNull(weather);
        IEnumerable<string> tiles = spawns.Select(spawn => spawn.ModifierId).SelectMany(id => Leaves(id).Prepend(id));
        IEnumerable<string> events = weather.Select(scheduled => scheduled.Kind).SelectMany(kind => Places(kind).Prepend(WeatherKinds.IdOf(kind)));
        return [.. tiles.Concat(events).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Gets a boss level's mechanics: the boss's own card, then the tiles its attacks place that have cards of their own.
    /// </summary>
    /// <param name="boss">The level's boss, or <see langword="null"/>.</param>
    /// <returns>The mechanics' ids; none for a level without a boss.</returns>
    public static IReadOnlyList<string> OfBoss(BossDefinition? boss)
    {
        if (boss is null)
        {
            return [];
        }

        IEnumerable<string> placed = boss.Phases.SelectMany(phase => phase.Attacks).Select(attack => attack.Kind).Distinct().SelectMany(kind => kind switch
        {
            BossAttackKind.FreezeColumn => [FrozenModifier.ModifierId],
            BossAttackKind.Burn => [AshModifier.ModifierId],
            BossAttackKind.Strike => [LightningModifier.ModifierId],
            BossAttackKind.Flood => [WeatherKinds.IdOf(WeatherKind.Flood)],
            BossAttackKind.Gust => [WeatherKinds.IdOf(WeatherKind.WindGust)],
            BossAttackKind.Bury => ["buried-sand"],
            BossAttackKind.Mirage => ["mirage"],
            BossAttackKind.Curse => ["curse"],
            BossAttackKind.Web => ["web"],
            BossAttackKind.Broadcast => ["glitch"],
            BossAttackKind.Thorns => ["thorn-vine"],
            BossAttackKind.Grab => ["tentacle"],
            BossAttackKind.Ink => ["ink"],
            BossAttackKind.Splat => ["pie"],
            _ => Array.Empty<string>(),
        });
        return [.. placed.Prepend(boss.Id).Distinct(StringComparer.Ordinal)];
    }

    // The tiles a tile leaves behind as it plays.
    private static IEnumerable<string> Leaves(string modifierId) => modifierId switch
    {
        LavaModifier.ModifierId => [AshModifier.ModifierId],
        "quicksand" => ["buried-sand"],
        "golden-idol" => ["stone"],
        "seed" => ["blossom"],
        "egg" => ["gem"],
        _ => [],
    };

    // The tiles a weather event places on the board.
    private static IEnumerable<string> Places(WeatherKind kind) => kind switch
    {
        WeatherKind.GoldenHour => [CoinModifier.ModifierId],
        WeatherKind.Blizzard => [FrozenModifier.ModifierId],
        WeatherKind.Eruption => [LavaModifier.ModifierId, AshModifier.ModifierId],
        WeatherKind.Thunderstorm => [LightningModifier.ModifierId],
        WeatherKind.Sandstorm => ["quicksand", "buried-sand"],
        WeatherKind.MeteorShower => ["stone", "star"],
        WeatherKind.PowerSurge => ["glitch"],
        WeatherKind.Eclipse => ["curse"],
        WeatherKind.Fireworks => ["golden-ticket", "pie"],
        _ => [],
    };
}
