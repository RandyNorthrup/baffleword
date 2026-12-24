// <copyright file="ArcadeBossReader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using Baffleword.Core.Arcade.Json;

/// <summary>
/// Reads the catalog's bosses and checks the boss levels that bring them: each boss has a name, a world, a HP
/// above zero, a telegraph of at least 1.5 s and two phases, each with a countdown above zero and known attacks; a boss
/// level names a known boss of its own world, has three star times under its timer, and is its world's last level.
/// </summary>
internal static class ArcadeBossReader
{
    /// <summary>The number of phases a boss fights in.</summary>
    public const int PhaseCount = 2;

    private static readonly Dictionary<string, BossAttackKind> _kinds = new(StringComparer.Ordinal)
    {
        ["steal-letters"] = BossAttackKind.StealLetters,
        ["freeze-column"] = BossAttackKind.FreezeColumn,
        ["burn"] = BossAttackKind.Burn,
        ["strike"] = BossAttackKind.Strike,
        ["flood"] = BossAttackKind.Flood,
        ["bury"] = BossAttackKind.Bury,
        ["mirage"] = BossAttackKind.Mirage,
        ["gear-turn"] = BossAttackKind.GearTurn,
        ["overdrive"] = BossAttackKind.Overdrive,
        ["curse"] = BossAttackKind.Curse,
        ["web"] = BossAttackKind.Web,
        ["beam"] = BossAttackKind.Beam,
        ["gravity-flip"] = BossAttackKind.GravityFlip,
        ["broadcast"] = BossAttackKind.Broadcast,
        ["scramble"] = BossAttackKind.Scramble,
        ["pounce"] = BossAttackKind.Pounce,
        ["thorns"] = BossAttackKind.Thorns,
        ["grab"] = BossAttackKind.Grab,
        ["ink"] = BossAttackKind.Ink,
        ["juggle"] = BossAttackKind.Juggle,
        ["splat"] = BossAttackKind.Splat,
        ["gust"] = BossAttackKind.Gust,
    };

    /// <summary>
    /// Reads the bosses.
    /// </summary>
    /// <param name="entries">The catalog's bosses.</param>
    /// <param name="problems">Receives every problem found.</param>
    /// <returns>The bosses by id.</returns>
    public static Dictionary<string, BossDefinition> Read(IReadOnlyList<BossEntry>? entries, List<string> problems)
    {
        var bosses = new Dictionary<string, BossDefinition>(StringComparer.Ordinal);
        foreach (BossEntry entry in entries ?? [])
        {
            string id = entry.Id ?? string.Empty;
            string where = $"Boss '{id}'";
            if (id.Length == 0 || bosses.ContainsKey(id))
            {
                problems.Add(id.Length == 0 ? "A boss has no id." : $"{where} is listed twice.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.World))
            {
                problems.Add($"{where} needs a name and a world.");
            }

            if (entry.Hp <= 0)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: its HP must be above zero, not {entry.Hp}."));
            }

            if (!double.IsFinite(entry.Telegraph) || entry.Telegraph < BossDefinition.ShortestTelegraph.TotalSeconds)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: its telegraph must last at least {BossDefinition.ShortestTelegraph.TotalSeconds} s, not {entry.Telegraph} s."));
            }

            IReadOnlyList<BossPhaseEntry> phases = entry.Phases ?? [];
            if (phases.Count != PhaseCount)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: a boss fights in {PhaseCount} phases; it has {phases.Count}."));
            }

            bosses[id] = new BossDefinition
            {
                Id = id,
                Name = entry.Name ?? string.Empty,
                World = entry.World ?? string.Empty,
                Hp = entry.Hp,
                Telegraph = double.IsFinite(entry.Telegraph) && entry.Telegraph > 0 ? TimeSpan.FromSeconds(entry.Telegraph) : TimeSpan.Zero,
                Phases = [.. phases.Select((phase, index) => ReadPhase(phase, $"{where} phase {index + 1}", problems))],
                BonkDamage = Math.Max(0, entry.BonkDamage),
                InterruptLetters = entry.Interrupt?.Letters ?? 0,
                InterruptDamage = entry.Interrupt?.Damage ?? 0,
                FlameTime = entry.Flames is { Seconds: > 0 } flames && double.IsFinite(flames.Seconds) ? TimeSpan.FromSeconds(flames.Seconds) : TimeSpan.Zero,
                FlameBonus = entry.Flames?.Bonus ?? 0,
            };
        }

        return bosses;
    }

    /// <summary>
    /// Reads a level's boss and star times, when it names a boss.
    /// </summary>
    /// <param name="entry">The level.</param>
    /// <param name="where">The level, for problems.</param>
    /// <param name="worldId">The id of the level's world.</param>
    /// <param name="timer">The level's timer.</param>
    /// <param name="bosses">The catalog's bosses.</param>
    /// <param name="problems">Receives every problem found.</param>
    /// <returns>The boss and the star times, or none for a level without a boss.</returns>
    public static (BossDefinition? Boss, IReadOnlyList<TimeSpan> StarTimes) ReadLevel(LevelEntry entry, string where, string worldId, TimeSpan timer, IReadOnlyDictionary<string, BossDefinition> bosses, List<string> problems)
    {
        if (entry.Boss is not { } id)
        {
            return (null, []);
        }

        if (!bosses.TryGetValue(id, out BossDefinition? boss))
        {
            problems.Add($"{where}: the boss '{id}' is unknown.");
            return (null, []);
        }

        if (!string.Equals(boss.World, worldId, StringComparison.Ordinal))
        {
            problems.Add($"{where}: the boss '{id}' belongs to '{boss.World}'.");
        }

        IReadOnlyList<double> times = entry.StarTimes ?? [];
        if (times.Count != ArcadeLevelDefinition.MaximumStars || times[0] is < 0 or > 0 || times.Any(time => !double.IsFinite(time) || time < 0 || time >= timer.TotalSeconds)
            || times.Zip(times.Skip(1)).Any(pair => pair.Second <= pair.First))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: a boss level needs three star times, from 0 and rising, under its timer; it has [{string.Join(", ", times)}]."));
            return (boss, []);
        }

        return (boss, [.. times.Select(TimeSpan.FromSeconds)]);
    }

    /// <summary>
    /// Refuses a boss level anywhere but its world's last.
    /// </summary>
    /// <param name="world">The world, read.</param>
    /// <param name="where">The world, for problems.</param>
    /// <param name="problems">Receives every problem found.</param>
    public static void CheckLast(ArcadeWorld world, string where, List<string> problems)
    {
        for (int i = 0; i < world.Levels.Count - 1; i++)
        {
            if (world.Levels[i].Boss is not null)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where} level {i + 1}: a boss level must be the world's last."));
            }
        }
    }

    private static BossPhaseDefinition ReadPhase(BossPhaseEntry entry, string where, List<string> problems)
    {
        if (!double.IsFinite(entry.Countdown) || entry.Countdown <= 0)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: its countdown must be above zero, not {entry.Countdown} s."));
        }

        // A count left out is one.
        int perCountdown = entry.PerCountdown == 0 ? 1 : entry.PerCountdown;
        if (perCountdown < 1)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: each countdown brings at least one attack, not {entry.PerCountdown}."));
        }

        IReadOnlyList<BossAttackEntry> attacks = entry.Attacks ?? [];
        if (attacks.Count == 0)
        {
            problems.Add($"{where} has no attacks.");
        }

        List<BossAttack> read = [];
        foreach (BossAttackEntry attack in attacks)
        {
            if (attack.Kind is null || !_kinds.TryGetValue(attack.Kind, out BossAttackKind kind))
            {
                problems.Add($"{where}: the attack '{attack.Kind}' is unknown.");
                continue;
            }

            int count = attack.Count == 0 ? 1 : attack.Count;
            if (count < 1 || attack.Layers < 0 || attack.Rows < 0 || attack.Columns < 0
                || (kind == BossAttackKind.FreezeColumn && attack.Layers < 1) || (kind == BossAttackKind.Burn && attack.Rows + attack.Columns < 1))
            {
                problems.Add($"{where}: the attack '{attack.Kind}' needs a count of at least 1, and layers to freeze or rows and columns to burn.");
            }

            read.Add(new BossAttack(kind, count, attack.Layers, attack.Rows, attack.Columns));
        }

        double seconds = double.IsFinite(entry.Countdown) && entry.Countdown > 0 ? entry.Countdown : 0;
        return new BossPhaseDefinition(TimeSpan.FromSeconds(seconds), Math.Max(1, perCountdown), read);
    }
}
