// <copyright file="ArcadeCatalogReader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using System.Text.RegularExpressions;
using Baffleword.Core.Arcade.Json;
using Baffleword.Core.Models;

/// <summary>
/// Turns the arcade catalog's JSON document into worlds, levels, Endless rules and tuning, collecting every problem it
/// finds so one run lists them all, each naming the world and level (or the tuning) it is in.
/// </summary>
internal static partial class ArcadeCatalogReader
{
    /// <summary>The shortest level timer, in seconds.</summary>
    public const double ShortestTimerSeconds = 30;

    /// <summary>The longest level timer, in seconds.</summary>
    public const double LongestTimerSeconds = 600;

    /// <summary>The most layers ice can be given: one per crack stage of its art.</summary>
    public const int MaximumIceLayers = 3;

    /// <summary>The most times as fast a bomb's fuse may burn on screen in its last seconds.</summary>
    public const double MaximumBombFastRate = 4;

    private const string TuningPlace = "Tuning";

    private static readonly GameMode[] _arcadeBoards = [GameMode.Standard, GameMode.BigBoard];

    /// <summary>
    /// Reads the document.
    /// </summary>
    /// <param name="document">The parsed JSON.</param>
    /// <param name="modifiers">The modifiers spawn tables may name.</param>
    /// <param name="problems">Receives every problem found.</param>
    /// <returns>The worlds in order, the Endless rules and the tuning; meaningful only when no problem was found.</returns>
    public static (List<ArcadeWorld> Worlds, EndlessDefinition Endless, ArcadeTuning Tuning) Read(ArcadeCatalogDocument document, ModifierCatalog modifiers, List<string> problems)
    {
        if (document.SchemaVersion != ArcadeCatalog.SchemaVersion)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"The arcade catalog has schema version {document.SchemaVersion}; this build reads version {ArcadeCatalog.SchemaVersion}."));
        }

        IReadOnlyList<WorldEntry> entries = document.Worlds ?? [];
        if (entries.Count == 0)
        {
            problems.Add("The arcade catalog has no worlds.");
        }

        ArcadeTuning tuning = ReadTuning(document.Tuning, problems);
        Dictionary<string, BossDefinition> bosses = ArcadeBossReader.Read(document.Bosses, problems);
        List<ArcadeWorld> worlds = [.. entries.Select((entry, index) => ReadWorld(entry, index, modifiers, tuning.Weather, bosses, problems))];
        CheckWorldOrder(worlds, problems);
        EndlessDefinition endless = document.Endless is { } endlessEntry
            ? ReadEndless(endlessEntry, modifiers, tuning.Weather, problems)
            : MissingEndless(problems);
        return ([.. worlds.OrderBy(world => world.Order)], endless, tuning);
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();

    // Lower-case words joined by single hyphens, such as verdant-meadow: the form look ids take.
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex LookIdPattern();

    private static EndlessDefinition MissingEndless(List<string> problems)
    {
        problems.Add("The arcade catalog has no Endless rules.");
        return new EndlessDefinition
        {
            Board = GameMode.Standard,
            StartTime = TimeSpan.Zero,
            MaximumTime = TimeSpan.Zero,
            TimeForWords = [],
            WaveLength = TimeSpan.Zero,
            DrainPerWave = 0,
            MaximumDrain = 1,
        };
    }

    private static ArcadeWorld ReadWorld(WorldEntry entry, int index, ModifierCatalog modifiers, WeatherTuning tuning, IReadOnlyDictionary<string, BossDefinition> bosses, List<string> problems)
    {
        string id = entry.Id ?? string.Empty;
        string where = id.Length > 0 ? $"World '{id}'" : string.Create(CultureInfo.InvariantCulture, $"World {index + 1}");
        if (!IdPattern().IsMatch(id))
        {
            problems.Add($"{where}: the id must be lower-case letters, digits and hyphens, starting with a letter.");
        }

        if (string.IsNullOrWhiteSpace(entry.Name))
        {
            problems.Add($"{where} has no name.");
        }

        string lookId = entry.LookId ?? string.Empty;
        if (!LookIdPattern().IsMatch(lookId))
        {
            problems.Add($"{where}: the look id '{lookId}' must be lower-case words joined by hyphens, such as verdant-meadow.");
        }

        if (entry.Color is null || !ColorPattern().IsMatch(entry.Color))
        {
            problems.Add($"{where}: the color '{entry.Color}' is not #RRGGBB.");
        }

        if (entry.StarsToUnlock < 0)
        {
            problems.Add($"{where}: the stars to unlock it can't be negative.");
        }

        IReadOnlyList<LevelEntry> levels = entry.Levels ?? [];
        var world = new ArcadeWorld
        {
            Id = id,
            Name = entry.Name ?? string.Empty,
            LookId = lookId,
            Order = entry.Order,
            Color = entry.Color ?? string.Empty,
            StarsToUnlock = entry.StarsToUnlock,
            Levels = [.. levels.Select((level, levelIndex) => ReadLevel(level, levelIndex, (where, id), modifiers, tuning, bosses, problems))],
        };
        ArcadeBossReader.CheckLast(world, where, problems);
        return world;
    }

    private static void CheckWorldOrder(List<ArcadeWorld> worlds, List<string> problems)
    {
        foreach (IGrouping<string, ArcadeWorld> duplicate in worlds.GroupBy(world => world.Id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            problems.Add($"Two worlds have the id '{duplicate.Key}'.");
        }

        foreach (IGrouping<string, ArcadeWorld> duplicate in worlds.Where(world => world.LookId.Length > 0).GroupBy(world => world.LookId, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            problems.Add($"Two worlds have the look id '{duplicate.Key}'.");
        }

        List<ArcadeWorld> ordered = [.. worlds.OrderBy(world => world.Order)];
        for (int i = 0; i < ordered.Count; i++)
        {
            ArcadeWorld world = ordered[i];
            if (world.Order != i + 1)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"World '{world.Id}': the world order must run 1, 2, 3 and so on; it is number {world.Order} where {i + 1} belongs."));
            }

            if (i == 0 && world.StarsToUnlock != 0)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"World '{world.Id}': the first world is open from the start, so it unlocks with 0 stars, not {world.StarsToUnlock}."));
            }

            if (i > 0 && world.StarsToUnlock < ordered[i - 1].StarsToUnlock)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"World '{world.Id}' unlocks with {world.StarsToUnlock} stars, fewer than '{ordered[i - 1].Id}' before it ({ordered[i - 1].StarsToUnlock})."));
            }
        }
    }

    private static ArcadeLevelDefinition ReadLevel(LevelEntry entry, int index, (string Where, string Id) world, ModifierCatalog modifiers, WeatherTuning tuning, IReadOnlyDictionary<string, BossDefinition> bosses, List<string> problems)
    {
        string where = string.Create(CultureInfo.InvariantCulture, $"{world.Where} level {index + 1}");
        if (entry.Number != index + 1)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the level numbers must run 1, 2, 3 and so on; this one is numbered {entry.Number}."));
        }

        GameMode board = ReadBoard(entry.Board, where, problems);
        if (!double.IsFinite(entry.Seconds) || entry.Seconds < ShortestTimerSeconds || entry.Seconds > LongestTimerSeconds)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the timer must be from {ShortestTimerSeconds} to {LongestTimerSeconds} seconds, not {entry.Seconds}."));
        }

        TimeSpan length = double.IsFinite(entry.Seconds) && entry.Seconds > 0 ? TimeSpan.FromSeconds(entry.Seconds) : TimeSpan.Zero;
        (BossDefinition? boss, IReadOnlyList<TimeSpan> starTimes) = ArcadeBossReader.ReadLevel(entry, where, world.Id, length, bosses, problems);

        // A boss level's stars come from the time left (its star times), not from a score.
        IReadOnlyList<int> stars = entry.Stars ?? [];
        if (entry.Boss is null && (stars.Count != ArcadeLevelDefinition.MaximumStars || stars[0] <= 0 || stars.Zip(stars.Skip(1)).Any(pair => pair.Second <= pair.First)))
        {
            problems.Add($"{where}: a level needs three star scores, above zero and rising; it has [{string.Join(", ", stars)}].");
        }

        CheckMinimumWords(entry.MinimumWords, where, problems);
        ArcadeBoardGoalKind goal = entry.Goal switch
        {
            "golden-word" => ArcadeBoardGoalKind.GoldenWord,
            "light-board" => ArcadeBoardGoalKind.LightBoard,
            _ => ArcadeBoardGoalKind.None,
        };
        if (entry.Goal is not null && goal == ArcadeBoardGoalKind.None)
        {
            problems.Add($"{where}: unknown board goal '{entry.Goal}'.");
        }

        if (entry.SlothAssist && (entry.Visitor is null or "sloth" || boss is not null))
        {
            problems.Add($"{where}: the sloth assist needs a non-boss creature encounter.");
        }

        if (entry.Visitor is not null && (RoamingCreature.Find(entry.Visitor) is null || boss is not null))
        {
            problems.Add($"{where}: an unknown visitor or a visit scheduled during a boss fight.");
        }

        return new ArcadeLevelDefinition
        {
            Goal = goal,
            Visitor = entry.Visitor,
            SlothAssist = entry.SlothAssist,
            Number = entry.Number,
            Board = board,
            Timer = double.IsFinite(entry.Seconds) && entry.Seconds > 0 ? TimeSpan.FromSeconds(entry.Seconds) : TimeSpan.Zero,
            StarScores = ScoresFor(entry.Boss, stars),
            Spawns = ReadSpawns(entry.Spawns, where, modifiers, problems),
            Weather = ReadWeather(entry.Weather, where, length, tuning, problems),
            MinimumWords = entry.MinimumWords,
            Boss = boss,
            StarTimes = starTimes,
        };
    }

    // A level's star scores: none for a boss level (its stars come from the time left); [1, 2, 3] standing in for a level
    // whose scores were refused, so reading goes on to report every problem.
    private static int[] ScoresFor(string? boss, IReadOnlyList<int> stars)
    {
        if (boss is not null)
        {
            return [];
        }

        return stars.Count == ArcadeLevelDefinition.MaximumStars ? [.. stars] : [1, 2, 3];
    }

    // A level's or wave's weather: known events, each announced after the start and over before the end, one at a time.
    private static List<WeatherSchedule> ReadWeather(IReadOnlyList<WeatherEntry>? entries, string where, TimeSpan length, WeatherTuning tuning, List<string> problems)
    {
        var read = new List<WeatherSchedule>();

        foreach (WeatherEntry entry in entries ?? [])
        {
            if (!WeatherKinds.TryParse(entry.Event, out WeatherKind kind))
            {
                problems.Add($"{where}: the weather '{entry.Event}' is unknown.");
                continue;
            }

            TimeSpan at = double.IsFinite(entry.At) && entry.At >= 0 ? TimeSpan.FromSeconds(entry.At) : TimeSpan.Zero;
            TimeSpan end = at + tuning.LengthOf(kind);
            TimeSpan lead = tuning.LeadOf(kind);
            if (!double.IsFinite(entry.At) || at < lead || end > length)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the {entry.Event} at {entry.At} s must start at least {lead.TotalSeconds} s in and end by {length.TotalSeconds} s."));
            }
            else if (read.Any(previous => at < previous.At || (at - lead < previous.At + tuning.LengthOf(previous.Kind) && !CanCombine(previous.Kind, kind))))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the {entry.Event} at {entry.At} s is announced before the event before it ends."));
            }

            read.Add(new WeatherSchedule(kind, at));
        }

        return read;
    }

    private static bool CanCombine(WeatherKind first, WeatherKind second) => (first, second) is
        (WeatherKind.Flood, WeatherKind.Thunderstorm) or (WeatherKind.Thunderstorm, WeatherKind.Flood) or
        (WeatherKind.Blizzard, WeatherKind.WindGust) or (WeatherKind.WindGust, WeatherKind.Blizzard);

    private static EndlessDefinition ReadEndless(EndlessEntry entry, ModifierCatalog modifiers, WeatherTuning tuning, List<string> problems)
    {
        const string Where = "Endless";
        GameMode board = ReadBoard(entry.Board, Where, problems);
        if (!(entry.StartSeconds > 0) || !double.IsFinite(entry.StartSeconds))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Where}: the clock must start above 0 seconds, not {entry.StartSeconds}."));
        }

        if (!(entry.MaximumSeconds >= entry.StartSeconds) || !double.IsFinite(entry.MaximumSeconds))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Where}: the clock's maximum ({entry.MaximumSeconds} s) must be at least its start ({entry.StartSeconds} s)."));
        }

        if (!(entry.WaveSeconds > 0) || !double.IsFinite(entry.WaveSeconds))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Where}: a wave must last above 0 seconds, not {entry.WaveSeconds}."));
        }

        if (!(entry.DrainPerWave >= 0) || !double.IsFinite(entry.DrainPerWave) || !(entry.MaximumDrain >= 1) || !double.IsFinite(entry.MaximumDrain))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Where}: the drain per wave can't be negative and the fastest drain must be at least 1; they are {entry.DrainPerWave} and {entry.MaximumDrain}."));
        }

        CheckMinimumWords(entry.MinimumWords, Where, problems);
        return new EndlessDefinition
        {
            RoamingVisitors = entry.RoamingVisitors,
            CycleFrom = entry.CycleFrom,
            Board = board,
            StartTime = Seconds(entry.StartSeconds),
            MaximumTime = Seconds(entry.MaximumSeconds),
            TimeForWords = ReadWordTimes(entry.SecondsForWords, Where, problems),
            WaveLength = Seconds(entry.WaveSeconds),
            DrainPerWave = entry.DrainPerWave,
            MaximumDrain = entry.MaximumDrain,
            Spawns = ReadSpawns(entry.Spawns, Where, modifiers, problems),
            Waves = ReadWaves(entry.Waves, modifiers, Seconds(entry.WaveSeconds), tuning, problems),
            MinimumWords = entry.MinimumWords,
        };
    }

    private static List<EndlessWave> ReadWaves(IReadOnlyList<EndlessWaveEntry>? entries, ModifierCatalog modifiers, TimeSpan waveLength, WeatherTuning tuning, List<string> problems)
    {
        IReadOnlyList<EndlessWaveEntry> waves = entries ?? [];
        var read = new List<EndlessWave>();
        for (int i = 0; i < waves.Count; i++)
        {
            EndlessWaveEntry wave = waves[i];
            string where = string.Create(CultureInfo.InvariantCulture, $"Endless wave {wave.From}");
            int previous = i == 0 ? 1 : waves[i - 1].From;
            if (wave.From <= previous)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"Endless: the waves' tables must start on rising waves from 2; entry {i + 1} starts on wave {wave.From}."));
            }

            read.Add(new EndlessWave(wave.From, ReadSpawns(wave.Spawns, where, modifiers, problems))
            {
                Weather = ReadWeather(wave.Weather, where, waveLength, tuning, problems),
            });
        }

        return read;
    }

    private static List<WordTimeBonus> ReadWordTimes(IReadOnlyList<WordTimeEntry>? entries, string where, List<string> problems)
    {
        IReadOnlyList<WordTimeEntry> times = entries ?? [];
        if (times.Count == 0)
        {
            problems.Add($"{where}: words must add time; the word times are missing.");
        }

        for (int i = 0; i < times.Count; i++)
        {
            WordTimeEntry entry = times[i];
            if (entry.Length < Setup.GameSetup.ShortestMinimumWordLength || (i > 0 && entry.Length <= times[i - 1].Length))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the word times' lengths must rise from {Setup.GameSetup.ShortestMinimumWordLength}; entry {i + 1} is {entry.Length}."));
            }

            if (!(entry.Seconds >= 0) || !double.IsFinite(entry.Seconds))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: a word of {entry.Length} letters can't add {entry.Seconds} seconds."));
            }
        }

        return [.. times.Select(entry => new WordTimeBonus(entry.Length, Seconds(entry.Seconds)))];
    }

    private static List<ModifierSpawn> ReadSpawns(IReadOnlyList<SpawnEntry>? entries, string where, ModifierCatalog modifiers, List<string> problems)
    {
        IReadOnlyList<SpawnEntry> spawns = entries ?? [];
        foreach (SpawnEntry spawn in spawns)
        {
            if (!modifiers.TryGet(spawn.Modifier, out _))
            {
                problems.Add($"{where}: the spawn modifier '{spawn.Modifier}' is unknown.");
            }

            if (!(spawn.Chance > 0 && spawn.Chance <= 1))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the '{spawn.Modifier}' spawn chance must be above 0 and at most 1, not {spawn.Chance}."));
            }

            if (spawn.Maximum < 1)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the '{spawn.Modifier}' spawn needs a maximum of at least 1, not {spawn.Maximum}."));
            }

            if (spawn.Charges < 0)
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the '{spawn.Modifier}' spawn can't start with {spawn.Charges} charges."));
            }
        }

        foreach (IGrouping<string?, SpawnEntry> duplicate in spawns.GroupBy(spawn => spawn.Modifier, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            problems.Add($"{where}: '{duplicate.Key}' spawns twice.");
        }

        return [.. spawns.Select(spawn => new ModifierSpawn(spawn.Modifier ?? string.Empty, spawn.Chance, spawn.Maximum, spawn.Charges))];
    }

    private static ArcadeTuning ReadTuning(TuningEntry? entry, List<string> problems)
    {
        if (entry is null)
        {
            problems.Add("The arcade catalog has no tuning.");
            entry = new TuningEntry();
        }

        if (!(entry.SlowedClockRate > 0 && entry.SlowedClockRate < 1))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: a slowed clock must drain above 0 and below 1 times its speed, not {entry.SlowedClockRate}."));
        }

        if (entry.PointsPerTournamentPoint < 1)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the points per Tournament point must be at least 1, not {entry.PointsPerTournamentPoint}."));
        }

        if (entry.RarityPointsPerTierSquared < 0)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the rarity points per tier squared can't be negative ({entry.RarityPointsPerTierSquared})."));
        }

        return new ArcadeTuning
        {
            Combo = ReadCombo(entry.Combo, problems),
            Fever = ReadFever(entry.Fever, problems),
            SlowedClockRate = entry.SlowedClockRate,
            PointsPerTournamentPoint = entry.PointsPerTournamentPoint,
            RarityPointsPerTierSquared = entry.RarityPointsPerTierSquared,
            Tiles = ReadTiles(entry.Tiles, problems),
            Weather = ReadWeatherTuning(entry.Weather, problems),
        };
    }

    private static TileTuning ReadTiles(TileTuningEntry? entry, List<string> problems)
    {
        const string Where = TuningPlace + ", tiles";
        if (entry is null)
        {
            problems.Add($"{TuningPlace}: the tiles' tuning is missing.");
            entry = new TileTuningEntry();
        }

        void Require(bool valid, string message)
        {
            if (!valid)
            {
                problems.Add($"{Where}: {message}");
            }
        }

        Require(entry.ClockSeconds > 0 && entry.ClockSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Clock must add above 0 and at most {LongestTimerSeconds} seconds, not {entry.ClockSeconds}."));
        Require(entry.CoinTileCoins >= 1, string.Create(CultureInfo.InvariantCulture, $"a Coin tile must give at least 1 coin, not {entry.CoinTileCoins}."));
        Require(entry.GemFullBankCoins >= 1, string.Create(CultureInfo.InvariantCulture, $"a Gem on a full bank must give at least 1 coin, not {entry.GemFullBankCoins}."));
        Require(entry.MaximumIceLayers is >= 1 and <= MaximumIceLayers, string.Create(CultureInfo.InvariantCulture, $"ice must have from 1 to {MaximumIceLayers} layers at most, not {entry.MaximumIceLayers}."));
        Require(entry.VineSpreadSeconds > 0 && entry.VineSpreadSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"vines must spread every 0 to {LongestTimerSeconds} seconds, not {entry.VineSpreadSeconds}."));
        Require(entry.VineMaximumShare > 0 && entry.VineMaximumShare <= 1, string.Create(CultureInfo.InvariantCulture, $"vines must be able to cover above 0 and at most all of the board, not {entry.VineMaximumShare}."));
        Require(entry.OvergrownClearShare > 0 && entry.OvergrownClearShare <= 1, string.Create(CultureInfo.InvariantCulture, $"the overgrown clear's share must be above 0 and at most 1, not {entry.OvergrownClearShare}."));
        Require(entry.AvalancheTiles >= 2, string.Create(CultureInfo.InvariantCulture, $"an avalanche must free at least 2 tiles, not {entry.AvalancheTiles}."));
        Require(entry.BombFuseSeconds > 0 && entry.BombFuseSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a bomb's fuse must burn above 0 and at most {LongestTimerSeconds} seconds, not {entry.BombFuseSeconds}."));
        Require(entry.BombFastSeconds > 0 && entry.BombFastSeconds <= entry.BombFuseSeconds, string.Create(CultureInfo.InvariantCulture, $"a bomb's fast fuse must be above 0 and at most its fuse, not {entry.BombFastSeconds}."));
        Require(entry.BombFastRate is >= 1 and <= MaximumBombFastRate, string.Create(CultureInfo.InvariantCulture, $"a bomb's fuse must burn 1 to {MaximumBombFastRate} times as fast in its last seconds, not {entry.BombFastRate}."));
        Require(entry.BombDefusePoints >= 0, string.Create(CultureInfo.InvariantCulture, $"a defused bomb can't take points away ({entry.BombDefusePoints})."));
        Require(entry.BombPenaltySeconds >= 0 && entry.BombPenaltySeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"an explosion must take from 0 to {LongestTimerSeconds} seconds, not {entry.BombPenaltySeconds}."));
        Require(entry.BombChainSeconds > 0 && entry.BombChainSeconds < entry.BombFuseSeconds, string.Create(CultureInfo.InvariantCulture, $"a bomb in a blast must go off above 0 seconds later and before a whole fuse, not {entry.BombChainSeconds}."));
        Require(entry.BombCloseCallSeconds > 0 && entry.BombCloseCallSeconds <= entry.BombFuseSeconds, string.Create(CultureInfo.InvariantCulture, $"a close call must be above 0 seconds and at most a fuse, not {entry.BombCloseCallSeconds}."));
        Require(entry.ChainReactionBombs >= 2, string.Create(CultureInfo.InvariantCulture, $"a chain reaction needs at least 2 bombs, not {entry.ChainReactionBombs}."));
        Require(entry.ExplosionRunBombs >= 1, string.Create(CultureInfo.InvariantCulture, $"Nine Lives needs at least 1 explosion, not {entry.ExplosionRunBombs}."));
        Require(entry.LavaBurnSeconds > 0 && entry.LavaBurnSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"lava must burn every 0 to {LongestTimerSeconds} seconds, not {entry.LavaBurnSeconds}."));
        Require(entry.BurnSeconds > 0 && entry.BurnSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a tile must burn above 0 and at most {LongestTimerSeconds} seconds, not {entry.BurnSeconds}."));
        Require(entry.AshClearTiles >= 1, string.Create(CultureInfo.InvariantCulture, $"Lava Hopper needs at least 1 Ash tile, not {entry.AshClearTiles}."));
        Require(entry.LightningChargeSeconds > 0 && entry.LightningChargeSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"lightning must stay charged above 0 and at most {LongestTimerSeconds} seconds, not {entry.LightningChargeSeconds}."));
        Require(entry.LightningChainPoints >= 0, string.Create(CultureInfo.InvariantCulture, $"a lightning chain can't take points away ({entry.LightningChainPoints})."));
        Require(entry.LongChainTiles >= 2, string.Create(CultureInfo.InvariantCulture, $"a long chain needs at least 2 tiles, not {entry.LongChainTiles}."));
        Require(entry.StunSeconds > 0 && entry.StunSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a stun must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.StunSeconds}."));
        Require(entry.PearlSeconds > 0 && entry.PearlSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Pearl must add above 0 and at most {LongestTimerSeconds} seconds, not {entry.PearlSeconds}."));
        Require(entry.DrainWordLength >= 3, string.Create(CultureInfo.InvariantCulture, $"a word must need at least 3 letters to drain the flood, not {entry.DrainWordLength}."));
        Require(entry.FreshFlipSeconds > 0 && entry.FreshFlipSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a flip must stay fresh above 0 and at most {LongestTimerSeconds} seconds, not {entry.FreshFlipSeconds}."));
        Require(entry.FlippedTileWordTiles >= 1, string.Create(CultureInfo.InvariantCulture, $"Gone with the Wind needs at least 1 flipped tile, not {entry.FlippedTileWordTiles}."));
        Require(entry.SpinnerSeconds > 0 && entry.SpinnerSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Spinner must turn every 0 to {LongestTimerSeconds} seconds, not {entry.SpinnerSeconds}."));
        Require(entry.FadeSeconds > 0 && entry.FadeSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Fading tile must fade after 0 to {LongestTimerSeconds} seconds, not {entry.FadeSeconds}."));
        return new TileTuning
        {
            ClockTime = Seconds(entry.ClockSeconds),
            CoinTileCoins = entry.CoinTileCoins,
            GemFullBankCoins = entry.GemFullBankCoins,
            MaximumIceLayers = entry.MaximumIceLayers,
            VineSpreadInterval = Seconds(entry.VineSpreadSeconds),
            VineMaximumShare = entry.VineMaximumShare,
            OvergrownClearShare = entry.OvergrownClearShare,
            AvalancheTiles = entry.AvalancheTiles,
            BombFuse = Seconds(entry.BombFuseSeconds),
            BombFastFuse = Seconds(entry.BombFastSeconds),
            BombFastRate = entry.BombFastRate,
            BombDefusePoints = entry.BombDefusePoints,
            BombPenalty = Seconds(entry.BombPenaltySeconds),
            BombChainDelay = Seconds(entry.BombChainSeconds),
            BombCloseCall = Seconds(entry.BombCloseCallSeconds),
            ChainReactionBombs = entry.ChainReactionBombs,
            ExplosionRunBombs = entry.ExplosionRunBombs,
            LavaBurnInterval = Seconds(entry.LavaBurnSeconds),
            BurnTime = Seconds(entry.BurnSeconds),
            AshClearTiles = entry.AshClearTiles,
            LightningCharge = Seconds(entry.LightningChargeSeconds),
            LightningChainPoints = entry.LightningChainPoints,
            LongChainTiles = entry.LongChainTiles,
            StunTime = Seconds(entry.StunSeconds),
            PearlTime = Seconds(entry.PearlSeconds),
            DrainWordLength = entry.DrainWordLength,
            FreshFlipTime = Seconds(entry.FreshFlipSeconds),
            FlippedTileWordTiles = entry.FlippedTileWordTiles,
            SpinnerInterval = Seconds(entry.SpinnerSeconds),
            FadeTime = Seconds(entry.FadeSeconds),
        };
    }

    private static WeatherTuning ReadWeatherTuning(WeatherTuningEntry? entry, List<string> problems)
    {
        const string Where = TuningPlace + ", weather";
        if (entry is null)
        {
            problems.Add($"{TuningPlace}: the weather's tuning is missing.");
            entry = new WeatherTuningEntry();
        }

        void Require(bool valid, string message)
        {
            if (!valid)
            {
                problems.Add($"{Where}: {message}");
            }
        }

        Require(entry.AnnounceSeconds >= 2 && entry.AnnounceSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"an event must be announced at least 2 seconds ahead, not {entry.AnnounceSeconds}."));
        Require(entry.GoldenHourSeconds > 0 && entry.GoldenHourSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"Golden Hour must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.GoldenHourSeconds}."));
        Require(entry.GoldenHourCoinChance > 0 && entry.GoldenHourCoinChance <= 1, string.Create(CultureInfo.InvariantCulture, $"Golden Hour's coin chance must be above 0 and at most 1, not {entry.GoldenHourCoinChance}."));
        Require(entry.BlizzardSeconds > 0 && entry.BlizzardSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Blizzard must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.BlizzardSeconds}."));
        Require(entry.BlizzardFrostSeconds > 0 && entry.BlizzardFrostSeconds <= entry.BlizzardSeconds, string.Create(CultureInfo.InvariantCulture, $"a Blizzard must freeze a tile every 0 seconds to its length, not {entry.BlizzardFrostSeconds}."));
        Require(entry.EruptionSeconds > 0 && entry.EruptionSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"an Eruption must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.EruptionSeconds}."));
        Require(entry.EruptionBombs >= 1, string.Create(CultureInfo.InvariantCulture, $"an Eruption must throw at least 1 lava bomb, not {entry.EruptionBombs}."));
        Require(entry.ThunderstormSeconds > 0 && entry.ThunderstormSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Thunderstorm must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.ThunderstormSeconds}."));
        Require(entry.ThunderstormFewestStrikes >= 1, string.Create(CultureInfo.InvariantCulture, $"a Thunderstorm must strike at least once, not {entry.ThunderstormFewestStrikes} times."));
        Require(entry.ThunderstormMostStrikes >= entry.ThunderstormFewestStrikes, string.Create(CultureInfo.InvariantCulture, $"a Thunderstorm's most strikes ({entry.ThunderstormMostStrikes}) must be at least its fewest."));
        Require(entry.WindGustSeconds > 0 && entry.WindGustSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Wind Gust must turn its tiles over above 0 and at most {LongestTimerSeconds} seconds, not {entry.WindGustSeconds}."));
        Require(entry.FloodSeconds > 0 && entry.FloodSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a Flood must last above 0 and at most {LongestTimerSeconds} seconds, not {entry.FloodSeconds}."));
        Require(entry.FloodRiseSeconds > 0 && entry.FloodRiseSeconds <= entry.FloodSeconds, string.Create(CultureInfo.InvariantCulture, $"the water must rise every 0 seconds to the flood's length, not {entry.FloodRiseSeconds}."));
        Require(entry.TurnAnnounceSeconds >= entry.AnnounceSeconds && entry.TurnAnnounceSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a board turn must be announced at least as early as the weather, not {entry.TurnAnnounceSeconds} s ahead."));
        Require(entry.BoardTurnSeconds > 0 && entry.BoardTurnSeconds <= LongestTimerSeconds, string.Create(CultureInfo.InvariantCulture, $"a board turn must play above 0 and at most {LongestTimerSeconds} seconds, not {entry.BoardTurnSeconds}."));
        return new WeatherTuning
        {
            AnnounceLead = Seconds(entry.AnnounceSeconds),
            GoldenHourTime = Seconds(entry.GoldenHourSeconds),
            GoldenHourCoinChance = entry.GoldenHourCoinChance,
            BlizzardTime = Seconds(entry.BlizzardSeconds),
            BlizzardFrostInterval = Seconds(entry.BlizzardFrostSeconds),
            EruptionTime = Seconds(entry.EruptionSeconds),
            EruptionBombs = entry.EruptionBombs,
            ThunderstormTime = Seconds(entry.ThunderstormSeconds),
            ThunderstormFewestStrikes = entry.ThunderstormFewestStrikes,
            ThunderstormMostStrikes = entry.ThunderstormMostStrikes,
            WindGustTime = Seconds(entry.WindGustSeconds),
            FloodTime = Seconds(entry.FloodSeconds),
            FloodRiseInterval = Seconds(entry.FloodRiseSeconds),
            BoardTurnLead = Seconds(entry.TurnAnnounceSeconds),
            BoardTurnTime = Seconds(entry.BoardTurnSeconds),
        };
    }

    private static ComboTuning ReadCombo(ComboEntry? entry, List<string> problems)
    {
        if (entry is null)
        {
            problems.Add($"{TuningPlace}: the combo meter's numbers are missing.");
            entry = new ComboEntry();
        }

        if (entry.MaximumSteps < 1 || entry.StepHundredths < 1 || entry.InvalidWordSteps < 0)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the combo meter needs at least 1 step worth at least 1 hundredth, and a word that isn't one can't cost fewer than 0 steps; they are {entry.MaximumSteps}, {entry.StepHundredths} and {entry.InvalidWordSteps}."));
        }

        if (!(entry.WindowSeconds > 0) || !double.IsFinite(entry.WindowSeconds) || !(entry.DrainSeconds > 0) || !double.IsFinite(entry.DrainSeconds))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the combo window and drain interval must be above 0 seconds; they are {entry.WindowSeconds} and {entry.DrainSeconds}."));
        }

        if (!(entry.WarmSteps >= 1 && entry.WarmSteps < entry.HotSteps && entry.HotSteps <= entry.MaximumSteps))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the combo heat steps must rise inside the meter (1 to {entry.MaximumSteps}, warm before hot); they are {entry.WarmSteps} and {entry.HotSteps}."));
        }

        return new ComboTuning
        {
            MaximumSteps = entry.MaximumSteps,
            HundredthsPerStep = entry.StepHundredths,
            InvalidWordPenalty = entry.InvalidWordSteps,
            Window = Seconds(entry.WindowSeconds),
            DrainInterval = Seconds(entry.DrainSeconds),
            WarmSteps = entry.WarmSteps,
            HotSteps = entry.HotSteps,
        };
    }

    private static FeverTuning ReadFever(FeverEntry? entry, List<string> problems)
    {
        if (entry is null)
        {
            problems.Add($"{TuningPlace}: Fever's numbers are missing.");
            entry = new FeverEntry();
        }

        if (entry.Multiplier < 1)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: Fever's multiplier must be at least 1, not {entry.Multiplier}."));
        }

        if (entry.WordLength < Setup.GameSetup.ShortestMinimumWordLength)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: the word length that starts Fever must be at least {Setup.GameSetup.ShortestMinimumWordLength}, not {entry.WordLength}."));
        }

        if (!(entry.Seconds > 0) || !double.IsFinite(entry.Seconds))
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{TuningPlace}: Fever must last above 0 seconds, not {entry.Seconds}."));
        }

        return new FeverTuning
        {
            Multiplier = entry.Multiplier,
            WordLength = entry.WordLength,
            Duration = Seconds(entry.Seconds),
        };
    }

    private static void CheckMinimumWords(int minimumWords, string where, List<string> problems)
    {
        if (minimumWords < 0)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: the minimum word count can't be negative ({minimumWords})."));
        }
    }

    private static GameMode ReadBoard(string? name, string where, List<string> problems)
    {
        if (name is not null && Enum.TryParse(name, ignoreCase: false, out GameMode board) && Array.IndexOf(_arcadeBoards, board) >= 0
            && string.Equals(board.ToString(), name, StringComparison.Ordinal))
        {
            return board;
        }

        problems.Add($"{where}: the board '{name}' is not an arcade board ({string.Join(" or ", _arcadeBoards)}).");
        return GameMode.Standard;
    }

    private static TimeSpan Seconds(double seconds) =>
        double.IsFinite(seconds) && seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
}
