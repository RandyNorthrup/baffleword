// <copyright file="ArcadeEvents.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <summary>
/// The achievement counters arcade play feeds: the achievement catalog's Arcade and Endless counters for the mechanics
/// M6 ships (levels, the Level Run's reach, combo, Fever, rare letters, Endless and world mastery), the way
/// <see cref="RoundEvents"/> feeds the classic rounds' counters.
/// </summary>
/// <remarks>
/// The achievement service awards only entries for available content. Saved level and run records also supply
/// progress for players upgrading from an earlier build.
/// </remarks>
public static class ArcadeEvents
{
    /// <summary>The length of a hazard-free word streak for Perfect Cascade.</summary>
    public const int PerfectCascadeWords = 10;

    /// <summary>The counter of levels cleared (Arcade Debut).</summary>
    public const string LevelsCleared = "arcade.levels-cleared";

    /// <summary>
    /// The counter of the highest arcade level played to its end, numbered across the Level Run
    /// (<see cref="ArcadeCatalog.ArcadeLevelNumber"/>; the Climber achievements).
    /// </summary>
    public const string HighestLevel = "arcade.highest-level";

    /// <summary>The counter of the best combo multiplier, in tenths: ×2.5 is 25 (the Combo King achievements).</summary>
    public const string BestComboTenths = "combo.best-multiplier-tenths";

    /// <summary>The counter of runs with at least <see cref="FeverPitchFevers"/> Fevers (Fever Pitch).</summary>
    public const string FeverPitchRuns = "fever.five-fever-runs";

    /// <summary>The counter of runs whose words used every one of <see cref="RareLetters"/> (Rare Collector).</summary>
    public const string RareLetterRuns = "score.rare-letter-runs";

    /// <summary>The counter of the best Endless score (the Score Attack achievements).</summary>
    public const string EndlessBestScore = "endless.best-score";

    /// <summary>The counter of the longest Endless run, in whole minutes (the Survivor achievements).</summary>
    public const string EndlessBestSurvivalMinutes = "endless.best-survival-minutes";

    /// <summary>The counter of ice layers thawed, by words or Torch (the Icebreaker achievements).</summary>
    public const string IceLayersThawed = "ice.layers-thawed";

    /// <summary>The counter of words that freed <see cref="TileTuning.AvalancheTiles"/> frozen tiles at once (Avalanche).</summary>
    public const string IceAvalanches = "ice.avalanches";

    /// <summary>The counter of vines cut, by words or Shears (the Gardener achievements).</summary>
    public const string VinesCut = "vines.cut";

    /// <summary>
    /// The counter of levels cleared while vines covered <see cref="TileTuning.OvergrownClearShare"/> of the board
    /// (Jungle Escape).
    /// </summary>
    public const string OvergrownClears = "vines.overgrown-clears";

    /// <summary>The counter of bombs defused, by words and by Defuse (Bomb Squad).</summary>
    public const string BombsDefused = "bombs.defused";

    /// <summary>The counter of bombs defused with under <see cref="TileTuning.BombCloseCall"/> left (Close Call).</summary>
    public const string BombCloseCalls = "bombs.close-calls";

    /// <summary>The counter of chains of explosions that reach <see cref="TileTuning.ChainReactionBombs"/> (Chain Reaction).</summary>
    public const string ChainReactions = "bombs.chain-reactions";

    /// <summary>The counter of runs that survive <see cref="TileTuning.ExplosionRunBombs"/> explosions (Nine Lives).</summary>
    public const string NineExplosionRuns = "bombs.nine-explosion-runs";

    /// <summary>The counter of lightning chains (Conductor).</summary>
    public const string LightningChains = "lightning.chains";

    /// <summary>The counter of chains of <see cref="TileTuning.LongChainTiles"/> tiles or more (Storm Chaser).</summary>
    public const string LongChains = "lightning.long-chains";

    /// <summary>The counter of floods drained from their highest (High and Dry).</summary>
    public const string TopRowDrains = "water.top-row-drains";

    /// <summary>The counter of levels cleared with the flood at its highest (Deep Diver).</summary>
    public const string DeepClears = "water.deep-clears";

    /// <summary>The counter of words through <see cref="TileTuning.FlippedTileWordTiles"/> freshly flipped tiles (Gone with the Wind).</summary>
    public const string FlippedTileWords = "wind.flipped-tile-words";

    /// <summary>The counter of levels cleared with <see cref="TileTuning.AshClearTiles"/> Ash tiles on the board (Lava Hopper).</summary>
    public const string AshClears = "lava.ash-clears";

    /// <summary>The counter of coins earned, from levels, Endless and the tiles that pay them (Coin Collector).</summary>
    public const string CoinsEarned = "economy.coins-earned";

    /// <summary>The counter of coins spent in the shop (Big Spender).</summary>
    public const string CoinsSpent = "economy.coins-spent";

    /// <summary>The counter of times the bank was filled to every consumable's cap (Hoarder).</summary>
    public const string BankFilled = "economy.bank-filled";

    /// <summary>The Fevers one run needs for Fever Pitch.</summary>
    public const int FeverPitchFevers = 5;

    /// <summary>The letters one run's words must use for Rare Collector.</summary>
    public const string RareLetters = "JQXZ";

    /// <summary>The bosses beaten using only three-letter words (Barehanded's kin).</summary>
    public const string ThreeLetterBossWins = "arcade.three-letter-boss-wins";

    /// <summary>The levels cleared after a Continue.</summary>
    public const string ContinueClears = "arcade.continue-clears";

    private const string MasteredSuffix = ".mastered";
    private const string BossDefeatsSuffix = ".boss-defeats";
    private const string BossPureDefeatsSuffix = ".boss-pure-defeats";
    private const int ShortestWordLetters = 3;

    private const int HundredthsPerTenth = 10;

    /// <summary>
    /// Gets the counter of a world's boss beaten.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns>The counter's id, such as <c>meadow.boss-defeats</c>.</returns>
    public static string BossDefeats(string worldId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return worldId + BossDefeatsSuffix;
    }

    /// <summary>
    /// Gets the counter of a world's boss beaten without a consumable used in its level.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns>The counter's id, such as <c>meadow.boss-pure-defeats</c>.</returns>
    public static string BossPureDefeats(string worldId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return worldId + BossPureDefeatsSuffix;
    }

    /// <summary>
    /// Gets a world's mastery counter (Meadow Master and the other worlds' mastery achievements).
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns>The counter id, such as <c>meadow.mastered</c>.</returns>
    public static string WorldMastered(string worldId)
    {
        ArgumentNullException.ThrowIfNull(worldId);
        return worldId + MasteredSuffix;
    }

    /// <summary>
    /// Gets the events of a Level Run level played to its end.
    /// </summary>
    /// <param name="result">The level's result.</param>
    /// <param name="arcadeLevel">The level's number across the Level Run (<see cref="ArcadeCatalog.ArcadeLevelNumber"/>).</param>
    /// <param name="tiles">The tiles' tuning the overgrown clear is judged by; the shipped tuning's when <see langword="null"/>.</param>
    /// <returns>
    /// A cleared level counts, and so does one cleared with vines over the overgrown clear's share of the board; the
    /// level number and the combo are offered as bests.
    /// </returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForLevel(ArcadeLevelResult result, int arcadeLevel, TileTuning? tiles = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentOutOfRangeException.ThrowIfLessThan(arcadeLevel, 1);
        List<ArcadeCounterEvent> events = [];
        if (result.Cleared)
        {
            events.Add(Total(LevelsCleared));
            TileTuning tuning = tiles ?? ArcadeTuning.Shipped.Tiles;
            if (result.OvergrownShare >= tuning.OvergrownClearShare)
            {
                events.Add(Total(OvergrownClears));
            }

            if (result.FloodAtItsHighest)
            {
                events.Add(Total(DeepClears));
            }

            if (result.AshTiles >= tuning.AshClearTiles)
            {
                events.Add(Total(AshClears));
            }

            events.AddRange(BossEvents(result));
            if (result.Continued)
            {
                events.Add(Total(ContinueClears));
            }
        }

        events.Add(Best(HighestLevel, arcadeLevel));
        events.Add(Best(BestComboTenths, result.BestComboHundredths / HundredthsPerTenth));
        return events;
    }

    /// <summary>
    /// Gets the events of a finished run.
    /// </summary>
    /// <param name="run">The run's record.</param>
    /// <returns>
    /// Fever Pitch and Rare Collector runs count; an Endless run offers its score, its whole minutes and its combo as
    /// bests (a Level Run's levels offered theirs as they finished).
    /// </returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForRun(ArcadeRunRecord run)
    {
        ArgumentNullException.ThrowIfNull(run);
        List<ArcadeCounterEvent> events = [];
        if (run.Outcome == ArcadeRunOutcome.WorldCleared && run.Mode is ArcadeMode.BossRush or ArcadeMode.WeeklyGauntlet)
        {
            events.Add(Total(run.Mode == ArcadeMode.BossRush ? "arcade.boss-rush-clears" : "arcade.weekly-gauntlets-finished"));
        }

        if (run.Fevers >= FeverPitchFevers)
        {
            events.Add(Total(FeverPitchRuns));
        }

        if (ArcadeLetters.IncludeAll(run.LettersUsed, RareLetters))
        {
            events.Add(Total(RareLetterRuns));
        }

        if (run.Mode == ArcadeMode.Endless)
        {
            events.Add(Best(EndlessBestScore, run.Score));
            events.Add(Best(EndlessBestSurvivalMinutes, (long)Math.Floor(run.PlayTime.TotalMinutes)));
            events.Add(Best(BestComboTenths, run.BestComboHundredths / HundredthsPerTenth));
        }

        return events;
    }

    /// <summary>
    /// Gets the events of what the tiles' modifiers and the weather did, on a word or a tick: ice layers thawed (one per
    /// layer a word took off), an avalanche when one word freed <see cref="TileTuning.AvalancheTiles"/> frozen tiles,
    /// vines cut, bombs defused (and the close calls among them), chain reactions (a chain's
    /// <see cref="TileTuning.ChainReactionBombs"/>th bomb), lightning chains (and the long ones), and drains from the
    /// flood's highest.
    /// </summary>
    /// <param name="effects">The applied effects, as a word's or a tick's result lists them.</param>
    /// <param name="tiles">The tiles' tuning; the shipped tuning's when <see langword="null"/>.</param>
    /// <returns>One event per counter that moved, with how far.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForEffects(IEnumerable<AppliedModifierEffect> effects, TileTuning? tiles = null)
    {
        ArgumentNullException.ThrowIfNull(effects);
        AppliedModifierEffect[] applied = [.. effects.Where(effect => effect.Applied)];
        int thawed = applied.Count(effect => effect.ModifierId == FrozenModifier.ModifierId && effect.Effect is SetModifierStateEffect or ClearModifierEffect);
        int freed = applied.Count(effect => effect.ModifierId == FrozenModifier.ModifierId && effect.Effect is ClearModifierEffect);
        int cut = applied.Count(effect => effect.ModifierId == VineModifier.ModifierId && effect.Effect is ClearModifierEffect);
        TileTuning tuning = tiles ?? ArcadeTuning.Shipped.Tiles;
        BombDefusedEffect[] defused = [.. applied.Select(effect => effect.Effect).OfType<BombDefusedEffect>()];
        LightningChainEffect[] chains = [.. applied.Select(effect => effect.Effect).OfType<LightningChainEffect>()];
        List<ArcadeCounterEvent> events = [];
        AddCount(events, IceLayersThawed, thawed);
        if (freed >= tuning.AvalancheTiles)
        {
            events.Add(Total(IceAvalanches));
        }

        AddCount(events, "kraken.tiles-freed", applied.Count(e => e.ModifierId == "tentacle" && e.Effect is ClearModifierEffect));
        AddCount(events, "tv.live-uses", applied.Count(e => e.ModifierId == "retro-tv" && e.Effect is CoinsEffect));
        AddCount(events, "tv.couch-potato", applied.Count(e => e.ModifierId == "retro-tv" && e.Effect is SetModifierStateEffect { State.Charges: 21 }));
        AddCount(events, VinesCut, cut);
        AddCount(events, BombsDefused, defused.Length);
        AddCount(events, BombCloseCalls, defused.Count(bomb => bomb.CloseCall));
        AddCount(events, ChainReactions, applied.Select(effect => effect.Effect).OfType<BombExplodedEffect>().Count(bomb => bomb.ChainPosition == tuning.ChainReactionBombs));
        AddCount(events, LightningChains, chains.Count(chain => chain.Tiles > 1));
        AddCount(events, LongChains, chains.Count(chain => chain.Tiles >= tuning.LongChainTiles));
        AddCount(events, TopRowDrains, applied.Select(effect => effect.Effect).OfType<WaterChangedEffect>().Count(water => water.DrainedFromTheHighest));
        return events;
    }

    /// <summary>
    /// Gets the events of a valid word: one through enough freshly flipped tiles (Gone with the Wind).
    /// </summary>
    /// <param name="result">The word.</param>
    /// <param name="tiles">The tiles' tuning; the shipped tuning's when <see langword="null"/>.</param>
    /// <returns>The events.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForWord(ArcadeWordResult result, TileTuning? tiles = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        List<ArcadeCounterEvent> events = [];
        if (result.IsValid)
        {
            AddCount(events, FlippedTileWords, result.FreshlyFlippedTiles >= (tiles ?? ArcadeTuning.Shipped.Tiles).FlippedTileWordTiles ? 1 : 0);
            int televisions = result.UsedModifiers.Count(t => t.ModifierId == "retro-tv");
            AddCount(events, "tv.tiles-used", televisions);
            AddCount(events, "tv.tuned", televisions);

            // A glitch tile can't be traced: a word beside it debugs it.
            AddCount(events, "glitch.tiles-debugged", result.Effects.Count(e => e.Applied && e.ModifierId == "glitch" && e.Effect is ClearModifierEffect));
            AddCount(events, "jungle.vaults-opened", result.UsedModifiers.Count(t => t.ModifierId == "glyph") >= 3 ? 1 : 0);
            AddCount(events, "panther.spotted", result.Boss?.Spotted == true ? 1 : 0);
            AddCount(events, "golden.words-found", result.CompletedGoal == ArcadeBoardGoalKind.GoldenWord ? 1 : 0);
            AddCount(events, "board.boards-lit", result.CompletedGoal == ArcadeBoardGoalKind.LightBoard ? 1 : 0);
            AddCount(events, "jungle.idols-escaped", result.EscapedBoulder ? 1 : 0);
            AddCount(events, "board.perfect-cascades", result.PerfectCascade ? 1 : 0);
        }

        return events;
    }

    /// <summary>
    /// Gets the events of an explosion in a run: the run's <see cref="TileTuning.ExplosionRunBombs"/>th survived (Nine
    /// Lives), once.
    /// </summary>
    /// <param name="runExplosions">The explosions in the run so far, this one included.</param>
    /// <param name="tiles">The tiles' tuning; the shipped tuning's when <see langword="null"/>.</param>
    /// <returns>The events.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForExplosions(int runExplosions, TileTuning? tiles = null) =>
        runExplosions == (tiles ?? ArcadeTuning.Shipped.Tiles).ExplosionRunBombs ? [Total(NineExplosionRuns)] : [];

    /// <summary>
    /// Gets the events of coins earned: a level's or an Endless run's award, the coins its tiles paid included.
    /// </summary>
    /// <param name="coins">The coins awarded.</param>
    /// <returns>The events; none for no coins.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForCoinsEarned(int coins) =>
        coins > 0 ? [new ArcadeCounterEvent(CoinsEarned, CounterKind.Total, coins)] : [];

    /// <summary>
    /// Gets the events of a change to the bank: coins spent on a purchase, and the bank filled to every consumable's cap
    /// when it wasn't before (a purchase or a Gem's charge filled the last stack).
    /// </summary>
    /// <param name="spent">The coins a purchase spent; 0 for none.</param>
    /// <param name="wasFull">Whether every stack was at its cap before the change.</param>
    /// <param name="isFull">Whether every stack is at its cap now.</param>
    /// <returns>The events.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForBank(int spent, bool wasFull, bool isFull)
    {
        List<ArcadeCounterEvent> events = [];
        AddCount(events, CoinsSpent, spent);
        if (isFull && !wasFull)
        {
            events.Add(Total(BankFilled));
        }

        return events;
    }

    /// <summary>
    /// Gets a value indicating whether the bank holds every consumable up to its cap.
    /// </summary>
    /// <param name="economy">The economy, for its consumables and their cap.</param>
    /// <param name="bank">The bank.</param>
    /// <returns><see langword="true"/> when every stack is full.</returns>
    public static bool IsBankFull(ArcadeEconomy economy, ConsumableBank bank)
    {
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(bank);
        return economy.Consumables.All(item => bank.IsFull(item.Id));
    }

    /// <summary>
    /// Gets the events of a consumable used: the layers Torch melted, the vines Shears cut, the bombs Defuse disarmed,
    /// and a Pump's drain from the flood's highest.
    /// </summary>
    /// <param name="use">What the consumable did.</param>
    /// <returns>The events; none for a consumable that clears nothing or was refused.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForConsumable(ConsumableUse use)
    {
        ArgumentNullException.ThrowIfNull(use);
        List<ArcadeCounterEvent> events = [];
        if (use.IsUsed && use.Drained is { DrainedFromTheHighest: true })
        {
            events.Add(Total(TopRowDrains));
        }

        if (!use.IsUsed || use.Cleared is not { } cleared)
        {
            return events;
        }

        switch (use.Consumable.Kind)
        {
            case ConsumableKind.MeltIce:
                AddCount(events, IceLayersThawed, cleared.Charges);
                break;
            case ConsumableKind.CutVines:
                AddCount(events, VinesCut, cleared.Squares.Count);
                break;
            case ConsumableKind.DefuseBombs:
                AddCount(events, BombsDefused, cleared.Squares.Count);
                break;
            default:
                break;
        }

        return events;
    }

    /// <summary>
    /// Gets the events of a change in world progress: a world whose every level now has three stars is mastered.
    /// </summary>
    /// <param name="before">The progress before a level was saved.</param>
    /// <param name="after">The progress after.</param>
    /// <returns>One event per world mastered by this change; none for a world already mastered.</returns>
    public static IReadOnlyList<ArcadeCounterEvent> ForProgress(WorldProgress before, WorldProgress after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        List<ArcadeCounterEvent> events = [
            .. after.Worlds
                .Where(world => IsMastered(world) && !WasMastered(before, world.World.Id))
                .Select(world => Total(WorldMastered(world.World.Id)))
        ];
        int earned = ArcadeCosmetic.EarnedCount(after);
        if (earned > ArcadeCosmetic.EarnedCount(before))
        {
            events.Add(new ArcadeCounterEvent("cosmetics.unlocked", CounterKind.Best, earned));
        }

        return events;
    }

    /// <summary>
    /// Passes events to the achievement service.
    /// </summary>
    /// <param name="achievements">The achievement service.</param>
    /// <param name="events">The events, in order.</param>
    /// <returns>The achievements the events unlocked: none while the Arcade's achievements have not shipped.</returns>
    /// <exception cref="ArgumentException">An event names a counter the catalog lacks, or of another kind.</exception>
    public static IReadOnlyList<Achievement> Report(IAchievementService achievements, IEnumerable<ArcadeCounterEvent> events)
    {
        ArgumentNullException.ThrowIfNull(achievements);
        ArgumentNullException.ThrowIfNull(events);
        List<Achievement> unlocked = [];
        foreach (ArcadeCounterEvent counted in events)
        {
            unlocked.AddRange(counted.Kind == CounterKind.Best
                ? achievements.RecordBest(counted.CounterId, counted.Value)
                : achievements.RecordEvent(counted.CounterId, counted.Value));
        }

        return unlocked;
    }

    private static bool IsMastered(WorldStanding world) => world.World.IsPlayable && world.Stars >= world.MaximumStars;

    private static bool WasMastered(WorldProgress progress, string worldId) => progress.Find(worldId) is { } standing && IsMastered(standing);

    private static void AddCount(List<ArcadeCounterEvent> events, string counterId, int count)
    {
        if (count > 0)
        {
            events.Add(new ArcadeCounterEvent(counterId, CounterKind.Total, count));
        }
    }

    private static ArcadeCounterEvent Total(string counterId) => new(counterId, CounterKind.Total, 1);

    private static ArcadeCounterEvent Best(string counterId, long value) => new(counterId, CounterKind.Best, value);

    // A boss beaten counts for its world, and as pure when no consumable was used in its level; with only three-letter
    // words, for the three-letter wins.
    private static List<ArcadeCounterEvent> BossEvents(ArcadeLevelResult result)
    {
        if (!result.BossDefeated)
        {
            return [];
        }

        List<ArcadeCounterEvent> events = [Total(BossDefeats(result.WorldId))];
        if (result.ConsumablesUsed == 0)
        {
            events.Add(Total(BossPureDefeats(result.WorldId)));
        }

        if (result.WordsFound > 0 && result.LongestWord.Length <= ShortestWordLetters)
        {
            events.Add(Total(ThreeLetterBossWins));
        }

        return events;
    }
}
