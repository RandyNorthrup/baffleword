// <copyright file="ArcadeSession.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>
/// One arcade board in play: a Level Run level or an Endless run. It owns the living board, the clock, the combo meter
/// and Fever; it judges traced paths (<see cref="Submit"/>), runs the cascade after every valid word, calls the tile
/// modifiers' hooks and lets play time pass (<see cref="Advance"/>). Everything is seeded from <see cref="Seed"/>, so
/// the same seed and the same moves at the same play times always give the same session.
/// </summary>
/// <remarks>
/// <para>
/// <b>Opening.</b> The board is the classic deal of the seed (<see cref="ArcadeBoardFactory"/>), and the spawn table
/// puts its modifiers on the tiles in reading order. When that board holds fewer words than
/// <see cref="ArcadeSessionRules.MinimumWords"/>, the next seeds from <see cref="ArcadeSeeds.DealStream"/> are dealt
/// (and dressed the same way), up to <see cref="BoardHealth.MaximumAttempts"/> more, keeping the richest.
/// </para>
/// <para>
/// <b>A valid word</b> is scored at the combo multiplier and Fever it finds. Then, in order: the used tiles' modifiers'
/// <see cref="TileModifier.OnUsed"/> run in path order and the neighboring tiles' <see cref="TileModifier.OnNeighborUsed"/>
/// in reading order (their effects applied as returned); Endless adds the word's time; the combo meter steps up; a word
/// of <see cref="FeverTuning.WordLength"/> letters or more, or filling the meter, starts Fever; and the used tiles
/// burst and the board cascades (<see cref="CascadeRoller"/>). A tile whose modifier stays when used
/// (<see cref="TileModifier.StaysWhenUsed"/>, judged before its effects) does not burst.
/// </para>
/// <para>
/// <b>Play time</b> drains the clock (by the wave's speed in Endless), drains an idle combo meter, runs Fever down and
/// ticks every modifier on the board in reading order. Endless waves change exactly at their boundaries. When the clock
/// runs out part way through, the meter, Fever and the modifiers get only the play time up to that moment, and nothing
/// a modifier's tick sets off applies once the clock is out: a finished session stays finished.
/// </para>
/// </remarks>
public sealed partial class ArcadeSession
{
    private readonly ArcadeScoring _scoring;
    private readonly WordResolver _resolver;
    private readonly IBoardSolver _solver;
    private readonly CascadeRoller _roller;
    private readonly ModifierCatalog _modifiers;
    private readonly SeededRandomSource _spread;
    private readonly IConsumableCharger? _charger;
    private readonly WeatherDirector _weather;
    private readonly ArcadeSpells _spells = new();
    private readonly Dictionary<int, TimeSpan> _flippedAt = [];
    private readonly List<TileMove> _tickMoves = [];
    private readonly HashSet<string> _found = new(StringComparer.Ordinal);
    private readonly List<ArcadeWord> _words = [];
    private int _safeWordStreak;
    private TimeSpan _weatherDelay;
    private bool _rainbow;
    private bool _ended;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeSession"/> class.
    /// </summary>
    /// <param name="rules">The rules: a level's or Endless's.</param>
    /// <param name="seed">The session's seed.</param>
    /// <param name="dictionary">The dictionary words are checked against.</param>
    /// <param name="solver">The solver that counts a board's words for <see cref="ArcadeSessionRules.MinimumWords"/>.</param>
    /// <param name="modifiers">The tile modifiers; <see cref="ModifierCatalog.Default"/> when <see langword="null"/>.</param>
    /// <param name="tournamentScoring">The Tournament length table; the shipped one when <see langword="null"/>.</param>
    /// <param name="charger">
    /// Where a Gem's consumable goes (the bank); without one every Gem counts as finding the bank full and gives its coins.
    /// </param>
    public ArcadeSession(
        ArcadeSessionRules rules,
        BoardSeed seed,
        IDictionaryProvider dictionary,
        IBoardSolver solver,
        ModifierCatalog? modifiers = null,
        IScoringService? tournamentScoring = null,
        IConsumableCharger? charger = null)
    {
        Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        ArgumentNullException.ThrowIfNull(dictionary);
        _solver = solver ?? throw new ArgumentNullException(nameof(solver));
        Seed = seed;
        _modifiers = modifiers ?? ModifierCatalog.Default;
        _scoring = new ArcadeScoring(rules.Board, tournamentScoring, rules.Tuning);
        _resolver = new WordResolver(dictionary, rules.MinimumWordLength);
        var health = new BoardHealth(solver, rules.MinimumWordLength, rules.MinimumWords);
        _spread = ArcadeSeeds.Open(seed, ArcadeSeeds.SpreadStream);
        _charger = charger;
        int grid = Models.GameModeConfig.ForMode(rules.Board).GridSize;
        _roller = new CascadeRoller(ArcadeSeeds.Open(seed, ArcadeSeeds.RerollStream), ArcadeSeeds.Open(seed, ArcadeSeeds.SpawnStream), rules.Spawns, _modifiers, health, grid * grid);
        (Board, OpeningDeals) = DealOpening(rules, seed, health, _roller);
        Timer = new ArcadeTimer(rules.StartTime, rules.MaximumTime, rules.Tuning.SlowedClockRate);
        Combo = new ComboMeter(rules.Tuning.Combo);
        Fever = new FeverState(rules.Tuning.Fever);
        _weather = new WeatherDirector(rules.Tuning.Weather, ArcadeSeeds.Open(seed, ArcadeSeeds.WeatherStream));
        Boss = rules.Boss is { } boss ? new BossFight(boss, ArcadeSeeds.Open(seed, ArcadeSeeds.BossStream)) : null;
        TimeSpan? arrival = rules.SlothAssist ? TimeSpan.FromSeconds(13) : null;
        Visits = rules.Visitor is null ? null : new RoamingVisit(rules.Visitor, ArcadeSeeds.Open(seed, ArcadeSeeds.VisitorStream), rules.WaveLength, arrival);
        Companion = rules.SlothAssist ? new RoamingVisit("sloth", ArcadeSeeds.Open(seed, ArcadeSeeds.VisitorStream ^ 0x534C4F54UL), arrival: TimeSpan.FromSeconds(9)) : null;
        Goal = rules.Goal == ArcadeBoardGoalKind.None ? null : new ArcadeBoardGoal(rules.Goal, Board);
        RefreshBoardPrompts();
        _weather.Schedule(rules.Mode == ArcadeMode.Endless ? rules.WeatherFor(1) : rules.Weather, TimeSpan.Zero);
    }

    /// <summary>Gets a value indicating whether the next accepted word earns the Rainbow multiplier.</summary>
    public bool RainbowReady => _rainbow;

    /// <summary>Gets the roaming encounter director when this stage can receive a visitor.</summary>
    public RoamingVisit? Visits { get; }

    /// <summary>Gets the helpful companion visiting during a regional threat.</summary>
    public RoamingVisit? Companion { get; }

    /// <summary>Gets this stage's optional board goal.</summary>
    public ArcadeBoardGoal? Goal { get; private set; }

    /// <summary>Gets the rules.</summary>
    public ArcadeSessionRules Rules { get; }

    /// <summary>Gets the seed every draw of the session comes from.</summary>
    public BoardSeed Seed { get; }

    /// <summary>Gets the living board.</summary>
    public ArcadeBoard Board { get; }

    /// <summary>Gets the clock.</summary>
    public ArcadeTimer Timer { get; }

    /// <summary>Gets the combo meter.</summary>
    public ComboMeter Combo { get; }

    /// <summary>Gets Fever.</summary>
    public FeverState Fever { get; }

    /// <summary>Gets the scoring the session's words are scored by.</summary>
    public ArcadeScoring Scoring => _scoring;

    /// <summary>Gets how many boards the opening dealt before one held enough words (1 when the first did).</summary>
    public int OpeningDeals { get; }

    /// <summary>Gets the score.</summary>
    public int Score { get; private set; }

    /// <summary>Gets the coins tile modifiers awarded during the session.</summary>
    public int CoinsEarned { get; private set; }

    /// <summary>Gets spell-words cast during this stage.</summary>
    public int SpellCount { get; private set; }

    /// <summary>Gets the words found, in the order found.</summary>
    public IReadOnlyList<ArcadeWord> Words => _words;

    /// <summary>Gets the longest word found (the first of that length), or an empty string.</summary>
    public string LongestWord => _words.Select(word => word.Word).Aggregate(string.Empty, (longest, word) => word.Length > longest.Length ? word : longest);

    /// <summary>
    /// Gets the letters the words found used, each once, in alphabetical order (a wildcard counts as the letter it
    /// became): what "use Q, Z, X and J in one run" is judged on.
    /// </summary>
    public string LettersUsed => ArcadeLetters.Of(_words.Select(word => word.Word));

    /// <summary>Gets the Endless wave, from 1; always 1 in a level.</summary>
    public int Wave { get; private set; } = 1;

    /// <summary>Gets a value indicating whether the session has ended: the time ran out, or it was ended early.</summary>
    public bool IsOver => _ended || Timer.IsOut;

    /// <summary>Gets the boss fight on a boss level (it ends play once the boss is beaten); otherwise <see langword="null"/>.</summary>
    public BossFight? Boss { get; }

    /// <summary>Gets the consumables used so far.</summary>
    public int ConsumablesUsed { get; private set; }

    /// <summary>Gets a value indicating whether the session was revived by a Continue.</summary>
    public bool Continued { get; private set; }

    /// <summary>
    /// Gets the hint the last Hint lit (<see cref="LightHint"/>) while the board stays as it was: a word found (its
    /// cascade) or a Shake puts it out. <see langword="null"/> when no hint is lit.
    /// </summary>
    public ArcadeHint? LitHint { get; private set; }

    /// <summary>Gets the share of the board's tiles overgrown with vines, from 0 to 1 (Jungle Escape).</summary>
    public double OvergrownShare => Board.Tiles.Count == 0 ? 0d : Board.Count(VineModifier.ModifierId) / (double)Board.Tiles.Count;

    /// <summary>Gets the bombs that have exploded in the session.</summary>
    public int Explosions { get; private set; }

    /// <summary>Gets the events of the weather playing now, in the order they started.</summary>
    public IReadOnlyList<WeatherKind> ActiveWeather => _weather.Active;

    /// <summary>Gets the weather clock adjusted for a helpful sloth visit.</summary>
    public TimeSpan WeatherTime => Timer.Elapsed - _weatherDelay;

    /// <summary>Gets the play time until which Anchor keeps board turns and wind gusts off the board.</summary>
    public TimeSpan AnchoredUntil { get; private set; }

    /// <summary>Gets a value indicating whether Anchor holds the board now.</summary>
    public bool IsAnchored => Timer.Elapsed < AnchoredUntil;

    /// <summary>
    /// Gets the tiles a Lightning Rod picked for the next Thunderstorm, by id, until that storm starts; otherwise
    /// <see langword="null"/>.
    /// </summary>
    public IReadOnlyList<int>? LightningRod => _weather.LightningRod;

    /// <summary>Gets a value indicating whether the flood's water is at its highest (all but the top row).</summary>
    public bool IsFloodAtItsHighest => Board.WaterRows > 0 && Board.WaterRows == Board.Rows - 1;

    /// <summary>
    /// Judges a traced path; a valid word scores, sets off its tiles' modifiers and cascades the board.
    /// </summary>
    /// <param name="path">The traced squares, in order.</param>
    /// <returns>What the path did.</returns>
    public ArcadeWordResult Submit(IReadOnlyList<TilePosition> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (IsOver)
        {
            return new ArcadeWordResult { Status = ArcadeWordStatus.SessionOver, Path = path, ComboStepsBefore = Combo.Steps, ComboStepsAfter = Combo.Steps };
        }

        WordResolution resolution = _resolver.Resolve(Board, path, _found, _scoring.PointsBeforeMultipliers);
        int stepsBefore = Combo.Steps;
        if (resolution.Status == ArcadeWordStatus.Valid)
        {
            return Accept(path, resolution, stepsBefore);
        }

        if (resolution.Status == ArcadeWordStatus.NotAWord)
        {
            Combo.CountInvalidWord();
        }

        return new ArcadeWordResult
        {
            Status = resolution.Status,
            Word = resolution.Word,
            Path = path,
            ComboStepsBefore = stepsBefore,
            ComboStepsAfter = Combo.Steps,
        };
    }

    /// <summary>
    /// Lets play time pass.
    /// </summary>
    /// <param name="elapsed">The real play time since the previous call; pauses are simply not passed.</param>
    /// <returns>What happened.</returns>
    public ArcadeTick Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (IsOver || elapsed == TimeSpan.Zero)
        {
            return ArcadeTick.Quiet;
        }

        var effects = new List<AppliedModifierEffect>();
        var weather = new List<WeatherNotice>();
        var boss = new List<BossNotice>();
        var visits = new List<VisitNotice>();
        int visitRevision = (Visits?.Revision ?? 0) + (Companion?.Revision ?? 0);
        _tickMoves.Clear();
        int? waveStarted = null;
        bool feverEnded = false;
        int drained = 0;
        TimeSpan left = elapsed;
        while (left > TimeSpan.Zero && !Timer.IsOut)
        {
            TimeSpan step = UntilNextWave(left);
            step = Companion?.LimitStep(step) ?? step;
            bool assist = Companion?.IsSlowing == true;
            if (Visits is not null)
            {
                TimeSpan window = assist ? Visits.LimitStep(step / 2) * 2 : Visits.LimitStep(step);
                step = TimeSpan.FromTicks(Math.Max(1, Math.Min(step.Ticks, window.Ticks)));
            }

            bool sloth = assist || Visits?.IsSlowing == true;
            if (_weather.NextMoment is { } moment)
            {
                long until = Math.Max(1, (moment - WeatherTime).Ticks * (sloth ? 2 : 1));
                step = TimeSpan.FromTicks(Math.Min(step.Ticks, until));
            }

            Timer.DrainRate = Rules.DrainFor(Wave) * (_weather.Active.Contains(WeatherKind.Overclock) ? 1.35 : 1.0) * (_weather.Active.Contains(WeatherKind.Heatwave) ? 1.5 : 1.0) * (sloth ? 0.5 : 1.0);
            TimeSpan before = Timer.Elapsed;
            Timer.Advance(step);

            // The play time the step really had: all of it, or up to the moment the clock ran out.
            TimeSpan played = Timer.Elapsed - before;
            drained += Combo.Advance(played);
            feverEnded |= Fever.Advance(played);
            TimeSpan hazardStep = sloth ? played / 2 : played;
            _weatherDelay += played - hazardStep;
            AdvanceAdventureHazards(effects);
            TickModifiers(hazardStep, effects);
            PlayWeather(effects, weather);
            PlayBoss(played, effects, boss);
            int beforeVisit = visits.Count;
            Visits?.Advance(assist ? played / 2 : played, Board, Combo, visits, _tickMoves, ref _wardReady);
            Companion?.Advance(played, Board, Combo, visits, _tickMoves, ref _wardReady);
            if (Companion?.IsSlowing == true && Visits?.Creature?.Id == "dragon" && visits.Skip(beforeVisit).Any(n => n.Creature.Id == "dragon" && n.Phase == VisitPhase.Strike && !n.Blocked))
            {
                Companion.FrightenWithFire(Board, Visits.Marks.Where(p => Visits.Burns(Board.TileAt(p).Id)).ToArray(), visits);
            }

            left -= step;
            if (Rules.WaveLength is { } wave && Timer.Elapsed >= wave * Wave)
            {
                Wave++;
                waveStarted = Wave;
                if (Rules.CycleFrom > 0 && Wave >= Rules.CycleFrom)
                {
                    Goal = new ArcadeBoardGoal(Wave % 2 == 0 ? ArcadeBoardGoalKind.GoldenWord : ArcadeBoardGoalKind.LightBoard, Board);
                    RefreshBoardPrompts();
                }

                _weather.Schedule(Rules.WeatherFor(Wave), WeatherTime);
                UseSpawns();
            }
        }

        Visits?.FrightenSloth(Board, effects, visits);
        Companion?.FrightenSloth(Board, effects, visits);
        AwardVisit(visits);
        bool visitChanged = (Visits?.Revision ?? 0) + (Companion?.Revision ?? 0) != visitRevision;
        if (visitChanged || effects.Any(effect => effect.Applied && effect.Effect is PlaceModifierEffect or ChangeFaceEffect or CycleTilesEffect or WaterChangedEffect))
        {
            OpenLastRoute(effects);
        }

        if (visitChanged || effects.Any(effect => effect.Applied))
        {
            RefreshBoardPrompts();
        }

        if (boss.Any(notice => notice.Kind == BossNoticeKind.Attack) || effects.Any(IsHazardTriggered))
        {
            _safeWordStreak = 0;
        }

        return new ArcadeTick
        {
            TimeUp = Timer.IsOut,
            WaveStarted = waveStarted,
            FeverEnded = feverEnded,
            ComboStepsDrained = drained,
            Effects = effects,
            Weather = weather,
            Moves = [.. _tickMoves],
            Boss = boss,
            Visits = visits,
            VisitChanged = visitChanged,
        };
    }

    /// <summary>
    /// Anchors the board (the Anchor consumable): board turns and wind gusts leave it alone for the time given, in play
    /// time. Refused while it is already anchored or the session is over.
    /// </summary>
    /// <param name="duration">How long it holds.</param>
    /// <returns><see langword="true"/> when it was anchored now.</returns>
    public bool Anchor(TimeSpan duration)
    {
        if (IsOver || IsAnchored)
        {
            return false;
        }

        AnchoredUntil = Timer.Elapsed + duration;
        return true;
    }

    /// <summary>
    /// Makes a tile a wildcard (the Wild consumable). The lit hint goes out, its letter gone.
    /// </summary>
    /// <param name="square">The tile's square.</param>
    public void MakeWild(TilePosition square)
    {
        TileModifier wildcard = _modifiers.Get(WildcardModifier.ModifierId);
        Board.Replace(square, Board.TileAt(square) with { Modifier = wildcard, ModifierState = wildcard.InitialState });
        LitHint = null;
        RefreshBoardPrompts();
    }

    /// <summary>
    /// Swaps two tiles, each with its modifier (the Swap consumable). The lit hint goes out.
    /// </summary>
    /// <param name="first">One square.</param>
    /// <param name="second">The other.</param>
    /// <returns>The two moves.</returns>
    public IReadOnlyList<TileMove> SwapTiles(TilePosition first, TilePosition second)
    {
        LitHint = null;
        IReadOnlyList<TileMove> moves = Board.Swap(first, second);
        RefreshBoardPrompts();
        return moves;
    }

    /// <summary>
    /// Smashes a tile (the Hammer consumable): it bursts and the cascade fills its square, as a word's would. The lit
    /// hint goes out.
    /// </summary>
    /// <param name="square">The tile's square.</param>
    /// <returns>The cascade.</returns>
    public CascadeResult Smash(TilePosition square)
    {
        LitHint = null;
        CascadeResult cascade = _roller.Cascade(Board, [square]);
        RefreshBoardPrompts();
        return cascade;
    }

    /// <summary>
    /// Sets the tiles the next Thunderstorm strikes (the Lightning Rod consumable), by where they are now; the storm
    /// finds them wherever they have moved by then.
    /// </summary>
    /// <param name="squares">The squares picked, in order.</param>
    public void SetLightningRod(IReadOnlyList<TilePosition> squares)
    {
        ArgumentNullException.ThrowIfNull(squares);
        _weather.SetLightningRod([.. squares.Select(square => Board.TileAt(square).Id)]);
    }

    /// <summary>
    /// Drains all the flood's water (the Pump consumable). Nothing happens on a dry board or once the session is over.
    /// </summary>
    /// <returns>The change, or <see langword="null"/> when the board was dry (or the session over).</returns>
    public WaterChangedEffect? DrainWater()
    {
        if (IsOver || Board.WaterRows == 0)
        {
            return null;
        }

        var drained = new WaterChangedEffect(Board.WaterRows, 0, Board.Rows - 1);
        Board.SetWater(0);
        return drained;
    }

    /// <summary>
    /// Ends the session early (the player quit); nothing counts after.
    /// </summary>
    public void End() => _ended = true;

    /// <summary>
    /// Revives a session whose clock ran out (the Continue): the time given goes back on the clock, and play resumes on
    /// the same board with the score, the combo's best and a boss fight's HP and phase kept.
    /// </summary>
    /// <param name="time">The time added.</param>
    /// <exception cref="InvalidOperationException">The session ended another way (quit, or its boss beaten), or still runs.</exception>
    public void Revive(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(time, TimeSpan.Zero);
        if (_ended || !Timer.IsOut)
        {
            throw new InvalidOperationException("Only a session whose clock ran out can be revived.");
        }

        Timer.Add(time);
        Continued = true;
    }

    /// <summary>
    /// Shakes the board (the Shake consumable): every tile without a modifier is rolled again on the session's
    /// re-roll stream (<see cref="CascadeRoller.Shake"/>). Nothing happens once the session is over.
    /// </summary>
    /// <returns>The squares rolled again.</returns>
    public ShakeResult Shake()
    {
        if (IsOver)
        {
            return ShakeResult.None;
        }

        LitHint = null;
        ShakeResult shake = _roller.Shake(Board);
        RefreshBoardPrompts();
        return shake;
    }

    /// <summary>
    /// Clears every tile of these modifiers at once (Torch melts the ice, Shears cut both kinds of vine): each keeps its
    /// letter and becomes a plain tile. Nothing happens once the session is over.
    /// </summary>
    /// <param name="modifierIds">The modifiers to clear, such as <see cref="FrozenModifier.ModifierId"/>.</param>
    /// <returns>The squares cleared, in reading order, and the charges they held (a frozen tile's layers).</returns>
    public ClearedTiles ClearModifiers(params string[] modifierIds)
    {
        ArgumentNullException.ThrowIfNull(modifierIds);
        if (IsOver)
        {
            return ClearedTiles.None;
        }

        TilePosition[] squares = [.. Board.Positions.Where(square => modifierIds.Any(Board.TileAt(square).Has))];
        int charges = 0;
        foreach (TilePosition square in squares)
        {
            charges += Board.TileAt(square).ModifierState.Charges;
            Board.Replace(square, Board.TileAt(square) with { Modifier = null, ModifierState = default });
        }

        return new ClearedTiles(squares, charges);
    }

    /// <summary>
    /// Lights the best word left (the Hint consumable; <see cref="FindHint"/>) as <see cref="LitHint"/>, until a word is
    /// found or the board is shaken.
    /// </summary>
    /// <returns>The hint lit, or <see langword="null"/> when the session is over or no word is left.</returns>
    public ArcadeHint? LightHint() => LitHint = FindHint();

    /// <summary>
    /// Finds the best word the board holds that the session hasn't found (what <see cref="LightHint"/> lights): the most
    /// points at no combo and no Fever, then the first in alphabetical order. Wildcards and tiles that can't be traced
    /// are left out, as the board's word count leaves them out.
    /// </summary>
    /// <returns>The word and its path, or <see langword="null"/> when the session is over or no word is left.</returns>
    public ArcadeHint? FindHint()
    {
        if (IsOver)
        {
            return null;
        }

        Models.GameBoard classic = Board.ToGameBoard();
        ArcadeHint? best = null;
        foreach (string solved in _solver.Solve(classic, Rules.MinimumWordLength))
        {
            string word = solved.ToUpperInvariant();
            if (_found.Contains(word) || !QuietWords.MayAsk(word) || !WordPathFinder.TryFind(classic, word, out IReadOnlyList<Models.BoardCell> cells))
            {
                continue;
            }

            TilePosition[] path = [.. cells.Select(cell => new TilePosition(cell.Row, cell.Column))];
            int points = _scoring.Score(word, path.Select(Board.TileAt), ArcadeLevelResult.NoCombo, 1).Total;
            if (best is null || points > best.Points || (points == best.Points && string.CompareOrdinal(word, best.Word) < 0))
            {
                best = new ArcadeHint(word, path, points);
            }
        }

        return best;
    }

    /// <summary>Counts a consumable used (<see cref="ConsumableEffects"/>).</summary>
    internal void CountConsumableUsed() => ConsumablesUsed++;

    private static (ArcadeBoard Board, int Deals) DealOpening(ArcadeSessionRules rules, BoardSeed seed, BoardHealth health, CascadeRoller roller)
    {
        ArcadeBoard Dress(BoardSeed dealt)
        {
            ArcadeBoard dressed = ArcadeBoardFactory.Deal(rules.Board, dealt);
            roller.Spawn(dressed, [.. dressed.Positions]);
            return dressed;
        }

        ArcadeBoard board = Dress(seed);
        if (health.MinimumWords == 0)
        {
            return (board, 1);
        }

        ArcadeBoard best = board;
        int bestWords = health.CountWords(board);
        int deals = 1;
        SeededRandomSource? more = null;
        while (bestWords < health.MinimumWords && deals <= BoardHealth.MaximumAttempts)
        {
            more ??= ArcadeSeeds.Open(seed, ArcadeSeeds.DealStream);
            board = Dress(ArcadeSeeds.NextSeed(more));
            deals++;
            int words = health.CountWords(board);
            if (words > bestWords)
            {
                best = board;
                bestWords = words;
            }
        }

        return (best, deals);
    }

    private static List<UsedModifier> UsedModifiers(IReadOnlyList<TilePosition> path, ArcadeTile[] tiles, IReadOnlyList<char> wildcardLetters)
    {
        var used = new List<UsedModifier>();
        int wildcard = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].Modifier is { } modifier)
            {
                char? letter = tiles[i].IsWildcard ? wildcardLetters[wildcard++] : null;
                used.Add(new UsedModifier(tiles[i].Id, path[i], modifier.Id, letter));
            }
        }

        return used;
    }

    // Whether an applied tick effect may break a traced path: a letter changed, a tile took a modifier (a vine spread),
    // or a tile's state changed whether it can be traced. A state change that leaves the tile as traceable as it was (a
    // vine at its cap restarting its spread clock) changes no path, and clearing a modifier only frees a tile.
    private bool ChangesTheBoard(ModifierEffect effect, bool selectableBefore) => effect switch
    {
        PlaceModifierEffect or ClearModifierEffect or ChangeFaceEffect or CycleTilesEffect or ReverseGravityEffect => true,
        SetModifierStateEffect set => Board.TileAt(set.Position).IsSelectable != selectableBefore,
        _ => false,
    };

    private void AddScore(int points) => Score = int.CreateSaturating((long)Score + points);

    private ArcadeWordResult Accept(IReadOnlyList<TilePosition> path, WordResolution resolution, int stepsBefore)
    {
        string word = resolution.Word;
        ArcadeTile[] tiles = [.. path.Select(square => Board.TileAt(square))];
        WordScore score = _scoring.Score(word, tiles, Combo.MultiplierHundredths, Fever.CurrentMultiplier);
        int skyMultiplier = (_weather.Active.Contains(WeatherKind.Aurora) ? 2 : 1) * (_rainbow ? 3 : 1);
        if (_rainbow)
        {
            _rainbow = false;
            _weather.CancelNext(WeatherKind.Rainbow, activeOnly: true);
        }

        if (word.Length < 6 && tiles.Any(tile => tile.Has("curse")))
        {
            score = score with { Total = Math.Max(1, score.Total / 2) };
        }

        score = score with { Total = int.CreateSaturating((long)score.Total * skyMultiplier), EventMultiplier = skyMultiplier };
        int scoreBefore = Score;
        AddScore(score.Total);
        _found.Add(word);
        _words.Add(new ArcadeWord(word, score.Total, Timer.Elapsed));

        List<UsedModifier> used = UsedModifiers(path, tiles, resolution.WildcardLetters);
        int flipped = tiles.Count(tile => _flippedAt.TryGetValue(tile.Id, out TimeSpan at) && Timer.Elapsed - at < Rules.Tuning.Tiles.FreshFlipTime);
        List<TilePosition> burst = [.. path.Where((square, i) => tiles[i].Modifier?.StaysWhenUsed(tiles[i].ModifierState) != true).Distinct()];
        var effects = new List<AppliedModifierEffect>();
        TimeSpan added = RunWordHooks(path, word, effects);
        ApplyMagnet(path, word, tiles, burst, effects, ref added);
        bool escapedBoulder = FollowBoulder(path, tiles);
        SpellCast? cast = ApplySpell(word, path, effects);
        if (cast is not null)
        {
            SpellCount++;
        }

        added += Timer.Add(Rules.TimeFor(word.Length));

        // The tiles the hooks burst (a defused bomb's neighbors, a lightning chain, crumbling Ash) go with the word's.
        foreach (AppliedModifierEffect applied in effects.Where(effect => effect.Applied && effect.Effect is BurstEffect))
        {
            TilePosition square = ((BurstEffect)applied.Effect).Position;
            if (!burst.Contains(square))
            {
                burst.Add(square);
            }
        }

        // A long word drains a row of the flood.
        if (word.Length >= Rules.Tuning.Tiles.DrainWordLength && Board.WaterRows > 0)
        {
            var drained = new WaterChangedEffect(Board.WaterRows, Board.WaterRows - 1, Board.Rows - 1);
            Board.SetWater(drained.RowsAfter);
            effects.Add(new AppliedModifierEffect(path[^1], WeatherKinds.SourceOf(WeatherKind.Flood), ModifierTrigger.Weather, drained, Applied: true));
        }

        IReadOnlyList<VisitNotice> visits = Visits?.Accept(word, path, Board, Timer) ?? [];
        if (Companion is not null)
        {
            visits = [.. visits, .. Companion.Accept(word, path, Board, Timer)];
        }

        AwardVisit(visits);
        int goalBonus = Goal?.Accept(word, path) ?? 0;
        AddScore(goalBonus);
        BossHit? hit = HitBoss(path, tiles, word, scoreBefore, effects);
        int awarded = Score - scoreBefore;
        _words[^1] = _words[^1] with { Points = awarded };
        bool filled = Combo.CountValidWord();
        for (int cogs = tiles.Count(tile => tile.Has("cog")); cogs > 0; cogs--)
        {
            filled |= Combo.CountValidWord();
        }

        bool feverStarted = (Fever.StartsFever(word) || filled) && Fever.Start();
        LitHint = null;
        CascadeResult cascade = _roller.Cascade(Board, burst);
        OpenLastRoute(effects);
        RefreshBoardPrompts();
        _safeWordStreak++;
        return new ArcadeWordResult
        {
            Status = ArcadeWordStatus.Valid,
            Word = word,
            Path = path,
            Score = score,
            UsedModifiers = used,
            Effects = effects,
            TimeAdded = added,
            ComboStepsBefore = stepsBefore,
            ComboStepsAfter = Combo.Steps,
            FeverStarted = feverStarted,
            Cascade = cascade,
            FreshlyFlippedTiles = flipped,
            PointsAwarded = awarded,
            Visits = visits,
            CompletedGoal = goalBonus > 0 ? Goal!.Kind : ArcadeBoardGoalKind.None,
            EscapedBoulder = escapedBoulder,
            Spell = cast,
            PerfectCascade = _safeWordStreak == ArcadeEvents.PerfectCascadeWords,
            Boss = hit,
        };
    }

    private void AwardVisit(IReadOnlyList<VisitNotice> notices)
    {
        foreach (VisitNotice notice in notices)
        {
            AddScore(notice.Points);
            CoinsEarned += notice.Coins;
            int charges = notice.ReturnedGems + (notice.Charge ? 1 : 0);
            for (int i = 0; i < charges; i++)
            {
                if (_charger?.TryCharge(_spread.NextDouble()) is null)
                {
                    CoinsEarned += Rules.Tuning.Tiles.GemFullBankCoins;
                }
            }
        }
    }

    private bool IsHazardTriggered(AppliedModifierEffect change) => change.Applied && change.Effect switch
    {
        BombExplodedEffect or LightningDischargedEffect or ChangeFaceEffect or BoardTurnEffect or TileFadedEffect => true,
        WaterChangedEffect water => water.RowsAfter > water.RowsBefore,
        PlaceModifierEffect place => _modifiers.TryGet(place.ModifierId, out TileModifier? modifier) && modifier.Kind == ModifierKind.Hazard,
        _ => false,
    };

    // The boss fight's moments due by now: its countdown, telegraph and attacks, and its burned tiles turning to Ash. Its
    // board changes apply as the weather's do, and put the lit hint out.
    private void PlayBoss(TimeSpan played, List<AppliedModifierEffect> effects, List<BossNotice> notices)
    {
        if (Boss is not { IsDefeated: false } fight || Timer.IsOut || played <= TimeSpan.Zero)
        {
            return;
        }

        BossStep step = fight.Advance(played, Timer.Elapsed, Board, IsAnchored, _weather.TakeLightningRod);
        notices.AddRange(step.Notices);
        if (fight.Boss.Id == "wizard" && step.Notices.Any(n => n.Kind == BossNoticeKind.Attack) && _words.Count > 0)
        {
            ArcadeWord? stolen = _words.Where(w => _found.Contains(w.Word)).MaxBy(w => w.Word.Length);
            if (stolen is not null && _found.Remove(stolen.Word))
            {
                Score = Math.Max(0, Score - stolen.Points);
                _words.Remove(stolen);
                int attack = notices.FindLastIndex(notice => notice.Kind == BossNoticeKind.Attack);
                notices[attack] = notices[attack] with { Stolen = stolen };
            }
        }

        string source = fight.Source;
        bool guarded = _wardReady && fight.Boss.Id is "fire-dragon" or "ice-dragon" && step.Notices.Any(notice => notice.Kind == BossNoticeKind.Attack);
        if (guarded)
        {
            _wardReady = false;
        }

        foreach (ModifierEffect effect in step.Effects)
        {
            bool applied = !guarded && ApplyWeather(effect);
            TilePosition square = effect.Square ?? new TilePosition(Board.Rows - 1, 0);
            effects.Add(new AppliedModifierEffect(square, source, ModifierTrigger.Boss, effect, applied) { TileId = TileIdOf(effect, applied) });
            if (applied)
            {
                LitHint = null;
            }
        }
    }

    private SpellCast? ApplySpell(string word, IReadOnlyList<TilePosition> path, List<AppliedModifierEffect> effects)
    {
        List<ModifierEffect> changes = [];
        SpellCast? cast = _spells.Cast(word, path, Board, _weather, Timer, _spread, changes);
        foreach (ModifierEffect change in changes)
        {
            TilePosition source = change.Square ?? path[^1];
            string id = Board.TileAt(source).Modifier?.Id ?? "spell";
            bool applied;
            if (change is ScoreBonusEffect bonus)
            {
                AddScore(bonus.Points);
                applied = true;
            }
            else
            {
                applied = ApplyWeather(change);
            }

            effects.Add(new AppliedModifierEffect(source, id, ModifierTrigger.Spell, change, applied));
        }

        return cast;
    }

    private void RefreshBoardPrompts()
    {
        Goal?.Refresh(Board, _solver, _found, Rules.MinimumWordLength);
        if (Boss is { Boss.Id: "sphinx", IsDefeated: false } sphinx)
        {
            var board = Board.ToGameBoard();
            if (!_found.Contains(sphinx.RiddleAnswer) && WordPathFinder.TryFind(board, sphinx.RiddleAnswer, out _))
            {
                return;
            }

            sphinx.SetRiddle([.. _solver.Solve(board, Rules.MinimumWordLength).Where(w => !_found.Contains(w) && QuietWords.MayAsk(w)).Order(StringComparer.Ordinal)]);
        }
    }

    // What a valid word does to the boss: each flaming tile it used scores the flame bonus, each hole next to it bonks
    // the boss and returns its letter, and the boss takes the word's points (bonuses included) with the bonks and an
    // interrupt; a word that beats it ends play.
    private BossHit? HitBoss(IReadOnlyList<TilePosition> path, ArcadeTile[] tiles, string word, int scoreBefore, List<AppliedModifierEffect> effects)
    {
        if (Boss is not { IsDefeated: false } fight)
        {
            return null;
        }

        string source = fight.Source;
        for (int i = 0; i < path.Count; i++)
        {
            if (tiles[i].Modifier?.Id == FlamingModifier.ModifierId && fight.Boss.FlameBonus > 0)
            {
                AddScore(fight.Boss.FlameBonus);
                effects.Add(new AppliedModifierEffect(path[i], source, ModifierTrigger.Boss, new ScoreBonusEffect(fight.Boss.FlameBonus), Applied: true));
            }
        }

        TilePosition[] holes = [
            .. Board.Positions.Where(square => Board.TileAt(square).Modifier?.Id == HoleModifier.ModifierId
                && path.Any(used => Board.NeighborsOf(used).Contains(square)))
        ];
        foreach (TilePosition hole in holes)
        {
            var returned = new ClearModifierEffect(hole);
            bool applied = ApplyToBoard(returned);
            effects.Add(new AppliedModifierEffect(hole, source, ModifierTrigger.Boss, returned, applied) { TileId = TileIdOf(returned, applied) });
        }

        bool spotted = fight.MarkedTile is { } eyes && tiles.Any(tile => tile.Id == eyes);
        int counterBonus = word == fight.RiddleAnswer ? 1200 : 0;
        BossHit hit = fight.Hit(Score - scoreBefore + counterBonus, holes.Length, word.Length, spotted) with { Spotted = spotted };
        if (hit.Defeated)
        {
            _ended = true;
        }

        return hit;
    }

    // The weather's moments due by now: notices reported, board changes applied, the hint put out by any that change
    // the board, and Golden Hour's spawn table switched as it starts and ends.
    private void PlayWeather(List<AppliedModifierEffect> effects, List<WeatherNotice> notices)
    {
        WeatherStep step = _weather.Advance(WeatherTime, Board, Board.WaterRows);
        bool wardedMeteors = false;
        foreach (WeatherKind arrival in step.Notices.Where(n => n.Phase == WeatherPhase.Started).Select(n => n.Kind))
        {
            if (arrival == WeatherKind.MeteorShower && _wardReady)
            {
                _wardReady = false;
                wardedMeteors = true;
                _weather.CancelNext(WeatherKind.MeteorShower, activeOnly: true);
            }

            if (arrival == WeatherKind.Rainbow)
            {
                _rainbow = true;
            }

            if (arrival == WeatherKind.Thunderstorm && Board.WaterRows > 0)
            {
                foreach (TilePosition square in Board.Positions.Where(Board.IsSubmerged))
                {
                    ArcadeTile tile = Board.TileAt(square);
                    Board.Replace(square, tile with { Modifier = _modifiers.Get("gold"), ModifierState = default });
                }

                Board.SetWater(0);
            }

            if (arrival == WeatherKind.WindGust && _weather.Active.Contains(WeatherKind.Blizzard))
            {
                foreach (TilePosition square in Board.Positions.Where(p => Board.TileAt(p).Has("frozen")))
                {
                    Board.Replace(square, Board.TileAt(square) with { Modifier = null, ModifierState = default });
                }
            }
        }

        notices.AddRange(step.Notices);
        foreach (WeatherEffect change in step.Effects)
        {
            if (Timer.IsOut)
            {
                break;
            }

            // Anchor keeps board turns and wind gusts off the board: their moments pass, changing nothing.
            bool held = IsAnchored && change.Kind is WeatherKind.BoardTurn or WeatherKind.WindGust;
            bool applied = !held && (!wardedMeteors || change.Kind != WeatherKind.MeteorShower) && ApplyWeather(change.Effect);
            TilePosition source = change.Effect.Square ?? new TilePosition(Board.Rows - 1, 0);
            effects.Add(new AppliedModifierEffect(source, WeatherKinds.SourceOf(change.Kind), ModifierTrigger.Weather, change.Effect, applied) { TileId = TileIdOf(change.Effect, applied) });
            if (applied)
            {
                LitHint = null;
            }
        }

        if (step.Notices.Any(notice => notice.Kind == WeatherKind.GoldenHour && notice.Phase != WeatherPhase.Announced))
        {
            UseSpawns();
        }
    }

    private bool ApplyWeather(ModifierEffect effect)
    {
        switch (effect)
        {
            case TimeChangeEffect time:
                Timer.Add(time.Amount);
                return true;
            case WaterChangedEffect water:
                Board.SetWater(water.RowsAfter);
                return true;
            case BoardTurnEffect:
                _tickMoves.AddRange(Board.TurnClockwise());
                return true;
            case ChangeFaceEffect face when ApplyToBoard(face):
                _flippedAt[Board.TileAt(face.Position).Id] = Timer.Elapsed;
                return true;
            default:
                return ApplyToBoard(effect);
        }
    }

    // The cascade's spawn table: the wave's, with Coins on Golden Hour's share of the new tiles while it lasts.
    private void UseSpawns()
    {
        IReadOnlyList<ModifierSpawn> table = Rules.SpawnsFor(Wave);
        if (_weather.IsGoldenHour)
        {
            table = [new ModifierSpawn(CoinModifier.ModifierId, Rules.Tuning.Weather.GoldenHourCoinChance, Board.Tiles.Count), .. table.Where(spawn => spawn.ModifierId != CoinModifier.ModifierId)];
        }

        _roller.UseSpawnTable(table);
    }

    // The used tiles' hooks in path order, then the neighbors' in reading order; returns the clock time they added.
    private TimeSpan RunWordHooks(IReadOnlyList<TilePosition> path, string word, List<AppliedModifierEffect> effects)
    {
        TimeSpan added = TimeSpan.Zero;
        foreach (TilePosition square in path)
        {
            ArcadeTile tile = Board.TileAt(square);
            if (tile.Modifier is { } modifier)
            {
                foreach (ModifierEffect effect in modifier.OnUsed(Context(square, tile, path, word)))
                {
                    effects.Add(Apply(square, modifier, ModifierTrigger.Used, effect, ref added));
                }
            }
        }

        var onPath = new HashSet<TilePosition>(path);
        foreach (TilePosition square in Board.Positions.Where(square => !onPath.Contains(square) && Board.NeighborsOf(square).Any(onPath.Contains)))
        {
            ArcadeTile tile = Board.TileAt(square);
            if (tile.Modifier is { } modifier)
            {
                foreach (ModifierEffect effect in modifier.OnNeighborUsed(Context(square, tile, path, word)))
                {
                    effects.Add(Apply(square, modifier, ModifierTrigger.NeighborUsed, effect, ref added));
                }
            }
        }

        return added;
    }

    private void TickModifiers(TimeSpan step, List<AppliedModifierEffect> effects)
    {
        // The tiles carrying a modifier when the tick starts tick once each; a modifier placed by another's tick waits
        // for the next one, and so does one whose state another's tick set (a bomb a blast sets off keeps exactly the
        // chain's delay, however long the step). Once the clock is out (in this step, or by an earlier effect) the
        // modifiers still age by the step but nothing they set off applies, so no tick can put time back on a finished
        // session's clock.
        List<(TilePosition Square, int TileId)> ticking = [.. Board.Positions.Where(square => Board.TileAt(square).Modifier is not null).Select(square => (square, Board.TileAt(square).Id))];
        var restated = new HashSet<int>();
        TimeSpan ignored = TimeSpan.Zero;
        foreach ((TilePosition original, int tileId) in ticking)
        {
            TilePosition square = original;
            if (Board.TileAt(square).Id != tileId && !Board.TryFind(tileId, out square))
            {
                continue;
            }

            ArcadeTile tile = Board.TileAt(square);
            if (tile.Id != tileId || tile.Modifier is not { } modifier || restated.Contains(tileId))
            {
                continue;
            }

            tile = tile with { ModifierState = tile.ModifierState with { Elapsed = tile.ModifierState.Elapsed + step } };
            Board.Replace(square, tile);
            foreach (ModifierEffect effect in modifier.OnTick(Context(square, tile, [], string.Empty), step))
            {
                if (Timer.IsOut)
                {
                    break;
                }

                bool selectableBefore = effect is SetModifierStateEffect set && Board.TileAt(set.Position).IsSelectable;
                AppliedModifierEffect applied = Apply(square, modifier, ModifierTrigger.Tick, effect, ref ignored);
                effects.Add(applied);
                if (applied is { Applied: true, Effect: SetModifierStateEffect other } && other.Position != square)
                {
                    restated.Add(Board.TileAt(other.Position).Id);
                }

                if (applied.Effect is BombExplodedEffect)
                {
                    Explosions++;
                }

                if (applied.Applied && ChangesTheBoard(applied.Effect, selectableBefore))
                {
                    // A tick that changes a letter or blocks a tile may break the lit hint's path, so it goes out.
                    LitHint = null;
                }
            }
        }
    }

    private ModifierContext Context(TilePosition square, ArcadeTile tile, IReadOnlyList<TilePosition> path, string word) => new()
    {
        Board = Board,
        Position = square,
        Tile = tile,
        Path = path,
        Word = word,
        Random = _spread,
        Tuning = Rules.Tuning,
    };

    private AppliedModifierEffect Apply(TilePosition source, TileModifier modifier, ModifierTrigger trigger, ModifierEffect effect, ref TimeSpan added)
    {
        bool applied;
        switch (effect)
        {
            case TimeChangeEffect time:
                TimeSpan change = Timer.Add(time.Amount);
                added += change;
                applied = change != TimeSpan.Zero;
                break;
            case ScoreBonusEffect bonus:
                applied = bonus.Points > 0;
                AddScore(Math.Max(0, bonus.Points));
                break;
            case CoinsEffect coins:
                applied = coins.Coins > 0;
                CoinsEarned += Math.Max(0, coins.Coins);
                break;
            case ChargeConsumableEffect charge:
                if (_charger?.TryCharge(charge.Draw) is { } consumableId)
                {
                    return new AppliedModifierEffect(source, modifier.Id, trigger, new ConsumableChargedEffect(consumableId), Applied: true);
                }

                // A full bank (or none to charge) pays the Gem in coins instead.
                int fallback = Rules.Tuning.Tiles.GemFullBankCoins;
                CoinsEarned += fallback;
                return new AppliedModifierEffect(source, modifier.Id, trigger, new CoinsEffect(fallback), Applied: true);
            case AdventureActionEffect { Id: "icicle" } fall:
                Board.IcicleColumn = fall.Position.Column;
                _icicleUntil = WeatherTime + TimeSpan.FromSeconds(4);
                applied = true;
                break;
            case ModifierEventEffect:
                applied = true;
                break;
            case BurstEffect burst:
                applied = Board.Contains(burst.Position);
                break;
            default:
                applied = ApplyToBoard(effect);
                break;
        }

        return new AppliedModifierEffect(source, modifier.Id, trigger, effect, applied) { TileId = TileIdOf(effect, applied) };
    }

    // The tile on an applied effect's square, as it is now (after the effect, before anything later moves it).
    private int? TileIdOf(ModifierEffect effect, bool applied) =>
        applied && effect.Square is { } square && Board.Contains(square) ? Board.TileAt(square).Id : null;

    private bool ApplyToBoard(ModifierEffect effect)
    {
        switch (effect)
        {
            case CycleTilesEffect cycle when !IsAnchored:
                IReadOnlyList<TileMove> moved = Board.Cycle(cycle.Squares);
                _tickMoves.AddRange(moved);
                return moved.Count > 0;
            case ReverseGravityEffect when !IsAnchored:
                Board.GravityReversed = !Board.GravityReversed;
                return true;
            case PlaceModifierEffect place when Board.Contains(place.Position) && Board.TileAt(place.Position).Modifier is null
                && _modifiers.TryGet(place.ModifierId, out TileModifier? placed):
                Board.Replace(place.Position, Board.TileAt(place.Position) with { Modifier = placed, ModifierState = placed.InitialState });
                return true;
            case ClearModifierEffect clear when Board.Contains(clear.Position) && Board.TileAt(clear.Position).Modifier is not null:
                Board.Replace(clear.Position, Board.TileAt(clear.Position) with { Modifier = null, ModifierState = default });
                return true;
            case SetModifierStateEffect state when Board.Contains(state.Position) && Board.TileAt(state.Position).Modifier is not null:
                Board.Replace(state.Position, Board.TileAt(state.Position) with { ModifierState = state.State });
                return true;
            case ChangeFaceEffect face when Board.Contains(face.Position) && face.Face.Length > 0
                && Board.Dice[Board.TileAt(face.Position).Die].Faces.Contains(face.Face, StringComparer.Ordinal):
                Board.Replace(face.Position, Board.TileAt(face.Position) with { Face = face.Face });
                return true;
            default:
                return false;
        }
    }

    // The play time to the next Endless wave boundary, or all of it.
    private TimeSpan UntilNextWave(TimeSpan left)
    {
        if (Rules.WaveLength is not { } wave)
        {
            return left;
        }

        TimeSpan untilWave = (wave * Wave) - Timer.Elapsed;
        return untilWave > TimeSpan.Zero && untilWave < left ? untilWave : left;
    }
}
