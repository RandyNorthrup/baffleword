// <copyright file="BossFight.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// A boss fight's rules: the boss's HP, which every valid word lowers by its arcade score; the
/// visible countdown, which ends in a telegraph of at least 1.5 s and then the attack; phase 2, from below half its HP,
/// with its shorter countdown and stronger attacks; and each attack's board change, made with A to C's mechanics. It runs
/// on the session's play time and on its own random stream, so the same seed and moves give the same fight.
/// </summary>
public sealed class BossFight
{
    private readonly IRandomSource _random;
    private readonly List<(int TileId, TimeSpan Until)> _flames = [];
    private List<BossAttack> _planned = [];
    private int _turn;

    /// <summary>
    /// Initializes a new instance of the <see cref="BossFight"/> class.
    /// </summary>
    /// <param name="boss">The boss.</param>
    /// <param name="random">The fight's own random stream.</param>
    public BossFight(BossDefinition boss, IRandomSource random)
    {
        Boss = boss ?? throw new ArgumentNullException(nameof(boss));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        Hp = boss.Hp;
        CountdownLeft = boss.Phases[0].Countdown;
    }

    /// <summary>Gets the boss.</summary>
    public BossDefinition Boss { get; }

    /// <summary>Gets the boss's HP now.</summary>
    public int Hp { get; private set; }

    /// <summary>Gets the phase the fight is in: 1, or 2 from below half the boss's HP.</summary>
    public int Phase { get; private set; } = 1;

    /// <summary>Gets where the fight stands.</summary>
    public BossStance Stance { get; private set; } = BossStance.Countdown;

    /// <summary>Gets the time left on the visible countdown (zero while the boss telegraphs or is beaten).</summary>
    public TimeSpan CountdownLeft { get; private set; }

    /// <summary>Gets the time left on the telegraph (zero unless the boss telegraphs).</summary>
    public TimeSpan TelegraphLeft { get; private set; }

    /// <summary>Gets the current counterplay prompt for the boss HUD.</summary>
    public string Challenge { get; private set; } = string.Empty;

    /// <summary>Gets the tile by which the Panther can be spotted during a telegraph.</summary>
    public int? MarkedTile { get; private set; }

    /// <summary>Gets the attacks the boss telegraphs now (none unless it telegraphs).</summary>
    public IReadOnlyList<BossAttack> Planned => _planned;

    /// <summary>Gets how many times the boss has attacked.</summary>
    public int AttacksMade { get; private set; }

    /// <summary>Gets a value indicating whether the boss is beaten.</summary>
    public bool IsDefeated => Stance == BossStance.Defeated;

    /// <summary>Gets the source the fight's board changes are reported under, such as <c>boss:mole-king</c>.</summary>
    public string Source => "boss:" + Boss.Id;

    /// <summary>Gets the phase the fight is in now.</summary>
    public BossPhaseDefinition CurrentPhase => Boss.Phases[Phase - 1];

    /// <summary>Gets the Sphinx's reachable answer.</summary>
    internal string RiddleAnswer { get; private set; } = string.Empty;

    /// <summary>
    /// Lets play time pass: the countdown runs, a telegraph starts when it ends, and the attack lands when the telegraph
    /// ends; burned tiles whose flames are out turn to Ash.
    /// </summary>
    /// <param name="played">The play time that passed.</param>
    /// <param name="now">The play time now, after it passed.</param>
    /// <param name="board">The board the attacks land on, as it is now.</param>
    /// <param name="anchored">Whether Anchor holds the board (a gust then changes nothing).</param>
    /// <param name="takeRod">Takes the tiles a waiting Lightning Rod picked, by id, if any, for the next strike.</param>
    /// <returns>The board changes, in order, and what to tell the screen.</returns>
    internal BossStep Advance(TimeSpan played, TimeSpan now, ArcadeBoard board, bool anchored, Func<IReadOnlyList<int>?> takeRod)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(takeRod);
        var effects = new List<ModifierEffect>();
        var notices = new List<BossNotice>();
        BurnOut(now, board, effects);
        TimeSpan left = played;
        while (left > TimeSpan.Zero && !IsDefeated)
        {
            if (Stance == BossStance.Countdown)
            {
                if (left < CountdownLeft)
                {
                    CountdownLeft -= left;
                    break;
                }

                left -= CountdownLeft;
                CountdownLeft = TimeSpan.Zero;
                Stance = BossStance.Telegraph;
                TelegraphLeft = Boss.Telegraph;
                _planned = [.. NextAttacks()];
                if (Boss.Id == "black-panther" && RandomPlain(board, []) is { } eyes)
                {
                    MarkedTile = board.TileAt(eyes).Id;
                    Challenge = $"Eyes at row {eyes.Row + 1}, column {eyes.Column + 1}. Trace that tile to interrupt.";
                }

                notices.Add(new BossNotice(BossNoticeKind.Telegraph, _planned, [], now - left));
                continue;
            }

            if (left < TelegraphLeft)
            {
                TelegraphLeft -= left;
                break;
            }

            left -= TelegraphLeft;
            TelegraphLeft = TimeSpan.Zero;
            var squares = new List<TilePosition>();
            foreach (BossAttack attack in _planned)
            {
                Attack(attack, board, anchored, takeRod, now, effects, squares);
            }

            notices.Add(new BossNotice(BossNoticeKind.Attack, _planned, squares, now - left));
            if (MarkedTile.HasValue)
            {
                MarkedTile = null;
                Challenge = string.Empty;
            }

            AttacksMade++;
            _planned = [];
            Stance = BossStance.Countdown;
            CountdownLeft = CurrentPhase.Countdown;
        }

        return new BossStep(effects, notices);
    }

    /// <summary>
    /// Takes a valid word's damage: its arcade score, each bonk's bonus, and the interrupt's bonus when a word long enough
    /// comes during the telegraph (no attack then; the countdown starts again). Below half its HP the boss enters phase 2,
    /// its countdown no longer than the phase's; at zero it is beaten.
    /// </summary>
    /// <param name="score">The points the word scored (its arcade score, bonuses included).</param>
    /// <param name="bonks">The holes the word was next to.</param>
    /// <param name="letters">The word's length.</param>
    /// <param name="spotted">Whether the word exposed the Panther during its telegraph.</param>
    /// <returns>What the word did.</returns>
    internal BossHit Hit(int score, int bonks, int letters, bool spotted = false)
    {
        if (IsDefeated)
        {
            return new BossHit(0, 0, Interrupted: false, EnteredPhaseTwo: false, Defeated: true, HpLeft: 0);
        }

        bool interrupted = Stance == BossStance.Telegraph && (spotted || (Boss.InterruptLetters > 0 && letters >= Boss.InterruptLetters));
        int damage = int.CreateSaturating((long)Math.Max(0, score) + ((long)bonks * Boss.BonkDamage) + (interrupted ? Boss.InterruptDamage : 0));
        Hp = Math.Max(0, Hp - damage);
        if (interrupted)
        {
            MarkedTile = null;
            Challenge = string.Empty;
            _planned = [];
            TelegraphLeft = TimeSpan.Zero;
            Stance = BossStance.Countdown;
            CountdownLeft = CurrentPhase.Countdown;
        }

        if (Hp == 0)
        {
            _planned = [];
            TelegraphLeft = TimeSpan.Zero;
            CountdownLeft = TimeSpan.Zero;
            Stance = BossStance.Defeated;
            return new BossHit(damage, bonks, interrupted, EnteredPhaseTwo: false, Defeated: true, HpLeft: 0);
        }

        bool phaseTwo = Phase == 1 && Hp < Boss.PhaseTwoHp;
        if (phaseTwo)
        {
            Phase = 2;
            if (Stance == BossStance.Countdown && CountdownLeft > CurrentPhase.Countdown)
            {
                CountdownLeft = CurrentPhase.Countdown;
            }
        }

        return new BossHit(damage, bonks, interrupted, phaseTwo, Defeated: false, Hp);
    }

    /// <summary>Chooses a riddle whose answer is available on the current board.</summary>
    /// <param name="available">Unplayed words in stable board order.</param>
    internal void SetRiddle(IReadOnlyList<string> available)
    {
        if (available.Contains(RiddleAnswer, StringComparer.Ordinal))
        {
            return;
        }

        (string Word, string Clue)[] riddles =
        [
            ("RAIN", "I fall from clouds."), ("SNOW", "I fall in flakes."), ("MOON", "I wax and wane."),
            ("SAND", "I fill an hourglass."), ("WIND", "You feel me but cannot see me."), ("ECHO", "I answer without a mouth."),
            ("TIME", "I pass without feet."), ("FIRE", "Feed me wood and I grow."), ("STAR", "I shine in the night sky."),
            ("BELL", "I have a tongue and ring."), ("TREE", "My rings tell my age."), ("TIDE", "The moon calls me in and out."),
            ("BOOK", "My leaves tell stories."), ("LAMP", "I light the dark."), ("ROSE", "I have petals and thorns."),
        ];
        foreach ((string word, string clue) in riddles)
        {
            if (available.Contains(word, StringComparer.Ordinal))
            {
                RiddleAnswer = word;
                Challenge = $"Riddle · {clue} ({word.Length} letters)";
                return;
            }
        }

        RiddleAnswer = available.FirstOrDefault(word => word.Length is >= 4 and <= 6) ?? string.Empty;
        Challenge = RiddleAnswer.Length == 0 ? string.Empty : $"Anagram · {string.Join(" ", RiddleAnswer.Order())}";
    }

    private static bool AboveWater(ArcadeBoard board, TilePosition square) => square.Row < board.Rows - board.WaterRows;

    // The phase's next attacks, taken in turn, round and round.
    private IEnumerable<BossAttack> NextAttacks()
    {
        BossPhaseDefinition phase = CurrentPhase;
        for (int i = 0; i < phase.AttacksPerCountdown; i++)
        {
            yield return phase.Attacks[_turn++ % phase.Attacks.Count];
        }
    }

    // A random plain tile above the water that no change this step has taken yet, if there is one.
    private TilePosition? RandomPlain(ArcadeBoard board, HashSet<TilePosition> taken)
    {
        TilePosition[] plain = [.. board.Positions.Where(square => AboveWater(board, square) && !taken.Contains(square) && TileFaces.IsPlain(board.TileAt(square)))];
        return plain.Length == 0 ? null : plain[_random.NextInt(plain.Length)];
    }

    private void Attack(BossAttack attack, ArcadeBoard board, bool anchored, Func<IReadOnlyList<int>?> takeRod, TimeSpan now, List<ModifierEffect> effects, List<TilePosition> squares)
    {
        var taken = new HashSet<TilePosition>(squares);
        switch (attack.Kind)
        {
            case BossAttackKind.StealLetters:
                for (int i = 0; i < attack.Count; i++)
                {
                    if (RandomPlain(board, taken) is { } square)
                    {
                        taken.Add(square);
                        squares.Add(square);
                        effects.Add(new PlaceModifierEffect(square, HoleModifier.ModifierId));
                    }
                }

                break;
            case BossAttackKind.FreezeColumn:
                int column = _random.NextInt(board.Columns);
                foreach (TilePosition square in board.Positions.Where(square => square.Column == column && AboveWater(board, square) && !taken.Contains(square) && TileFaces.IsPlain(board.TileAt(square))))
                {
                    squares.Add(square);
                    effects.Add(new PlaceModifierEffect(square, FrozenModifier.ModifierId));
                    effects.Add(new SetModifierStateEffect(square, new ModifierState(attack.Layers, TimeSpan.Zero)));
                }

                break;
            case BossAttackKind.Burn:
                var rows = new HashSet<int>(Enumerable.Range(0, attack.Rows).Select(_ => _random.NextInt(board.Rows - board.WaterRows > 0 ? board.Rows - board.WaterRows : 1)));
                var columns = new HashSet<int>(Enumerable.Range(0, attack.Columns).Select(_ => _random.NextInt(board.Columns)));
                foreach (TilePosition square in board.Positions.Where(square => (rows.Contains(square.Row) || columns.Contains(square.Column))
                    && AboveWater(board, square) && !taken.Contains(square) && TileFaces.IsPlain(board.TileAt(square))))
                {
                    squares.Add(square);
                    effects.Add(new PlaceModifierEffect(square, FlamingModifier.ModifierId));
                    _flames.Add((board.TileAt(square).Id, now + Boss.FlameTime));
                }

                break;
            case BossAttackKind.Strike:
                Strike(attack, board, takeRod, taken, effects, squares);
                break;
            case BossAttackKind.Flood:
                int water = board.WaterRows + effects.OfType<WaterChangedEffect>().Count();
                if (water < board.Rows - 1)
                {
                    effects.Add(new WaterChangedEffect(water, water + 1, board.Rows - 1));
                }

                break;
            case BossAttackKind.Gust:
                // Drawn either way, so an Anchor leaves the stream's later draws as they were; Anchor holds the line still.
                bool isRow = _random.NextInt(2) == 0;
                int line = _random.NextInt(isRow ? board.Rows : board.Columns);
                if (anchored)
                {
                    break;
                }

                foreach (TilePosition square in board.Positions.Where(square => isRow ? square.Row == line : square.Column == line))
                {
                    ArcadeTile tile = board.TileAt(square);
                    if (!tile.IsWildcard && TileFaces.Other(board, tile, _random) is { } face)
                    {
                        squares.Add(square);
                        effects.Add(new ChangeFaceEffect(square, face));
                    }
                }

                break;
            case BossAttackKind.Overdrive:
                effects.Add(new TimeChangeEffect(TimeSpan.FromSeconds(-attack.Count)));
                break;
            case BossAttackKind.GravityFlip:
                effects.Add(new ReverseGravityEffect());
                break;
            case BossAttackKind.Beam:
            case BossAttackKind.Juggle:
            case BossAttackKind.Scramble:
            case BossAttackKind.GearTurn:
                for (int i = 0; i < attack.Count; i++)
                {
                    MoveTiles(attack.Kind, board, anchored, effects, squares);
                }

                break;
            default:
                RegionalHazard(attack, board, taken, effects, squares);
                break;
        }
    }

    private void MoveTiles(BossAttackKind kind, ArcadeBoard board, bool anchored, List<ModifierEffect> effects, List<TilePosition> squares)
    {
        if (anchored)
        {
            return;
        }

        TilePosition start = new(_random.NextInt(board.Rows), _random.NextInt(board.Columns));
        CycleTilesEffect cycle;
        if (kind == BossAttackKind.Beam)
        {
            TilePosition other = new((start.Row + 1 + _random.NextInt(board.Rows - 1)) % board.Rows, _random.NextInt(board.Columns));
            cycle = new CycleTilesEffect([start, other]);
        }
        else
        {
            cycle = kind switch
            {
                BossAttackKind.GearTurn => CycleTilesEffect.Gear(board, start),
                BossAttackKind.Juggle => CycleTilesEffect.Rim(board),
                _ => CycleTilesEffect.Row(board, start.Row),
            };
        }

        squares.AddRange(cycle.Squares.Except(squares));
        effects.Add(cycle);
    }

    private void RegionalHazard(BossAttack attack, ArcadeBoard board, HashSet<TilePosition> taken, List<ModifierEffect> effects, List<TilePosition> squares)
    {
        string? hazard = attack.Kind switch
        {
            BossAttackKind.Bury => "buried-sand",
            BossAttackKind.Mirage => "mirage",
            BossAttackKind.Curse => "curse",
            BossAttackKind.Web => "web",
            BossAttackKind.Broadcast => "glitch",
            BossAttackKind.Pounce => StunnedModifier.ModifierId,
            BossAttackKind.Thorns => "thorn-vine",
            BossAttackKind.Grab => "tentacle",
            BossAttackKind.Ink => "ink",
            BossAttackKind.Splat => "pie",
            _ => null,
        };
        if (hazard is null)
        {
            return;
        }

        for (int i = 0; i < attack.Count && RandomPlain(board, taken) is { } square; i++)
        {
            squares.Add(square);
            taken.Add(square);
            effects.Add(new PlaceModifierEffect(square, hazard));
        }
    }

    // A strike charges random plain tiles; under a waiting Lightning Rod it strikes the tiles picked instead, where they
    // are now, when still plain and above the water, and draws nothing.
    private void Strike(BossAttack attack, ArcadeBoard board, Func<IReadOnlyList<int>?> takeRod, HashSet<TilePosition> taken, List<ModifierEffect> effects, List<TilePosition> squares)
    {
        if (takeRod() is { Count: > 0 } picked)
        {
            foreach (int tileId in picked)
            {
                if (board.TryFind(tileId, out TilePosition square) && AboveWater(board, square) && taken.Add(square) && TileFaces.IsPlain(board.TileAt(square)))
                {
                    squares.Add(square);
                    effects.Add(new PlaceModifierEffect(square, LightningModifier.ModifierId));
                }
            }

            return;
        }

        for (int i = 0; i < attack.Count; i++)
        {
            if (RandomPlain(board, taken) is { } square)
            {
                taken.Add(square);
                squares.Add(square);
                effects.Add(new PlaceModifierEffect(square, LightningModifier.ModifierId));
            }
        }
    }

    // Burned tiles still flaming when their time is up turn to Ash; a tile used in a word (gone) or changed meanwhile is let go.
    private void BurnOut(TimeSpan now, ArcadeBoard board, List<ModifierEffect> effects)
    {
        for (int i = _flames.Count - 1; i >= 0; i--)
        {
            (int tileId, TimeSpan until) = _flames[i];
            bool flaming = board.TryFind(tileId, out TilePosition square) && board.TileAt(square).Modifier?.Id == FlamingModifier.ModifierId;
            if (!flaming)
            {
                _flames.RemoveAt(i);
            }
            else if (now >= until)
            {
                effects.Add(new ClearModifierEffect(square));
                effects.Add(new PlaceModifierEffect(square, AshModifier.ModifierId));
                _flames.RemoveAt(i);
            }
        }
    }
}
