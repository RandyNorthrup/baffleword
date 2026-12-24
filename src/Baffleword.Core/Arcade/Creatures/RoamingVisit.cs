// <copyright file="RoamingVisit.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Achievements;
using Baffleword.Core.Random;

/// <summary>The deterministic play clock, telegraphs and counterplay of a visitor to a non-boss stage.</summary>
public sealed partial class RoamingVisit
{
    private readonly string _scheduled;
    private readonly IRandomSource _random;
    private readonly List<TilePosition> _marks = [];
    private readonly HashSet<TilePosition> _occupied = [];
    private readonly Dictionary<int, double> _flames = [];
    private readonly Dictionary<int, double> _shredded = [];
    private double _time;
    private double _due;
    private double _arrived;
    private double _nextCrawl = double.PositiveInfinity;
    private int _crawlDirection = 1;
    private int _number;
    private int _attacks;
    private int _loot;
    private int _stolenGems;
    private int _health;
    private int _burned;
    private bool _revealed;

    /// <summary>Initializes a new instance of the <see cref="RoamingVisit"/> class.</summary>
    /// <param name="scheduled">A chapter visitor, or roaming for the continuing Endless schedule.</param>
    /// <param name="random">Its independent deterministic stream.</param>
    /// <param name="firstWave">An Endless wave to let the player learn before the first visit.</param>
    /// <param name="arrival">A fixed entrance time for a scripted companion.</param>
    public RoamingVisit(string scheduled, IRandomSource random, TimeSpan? firstWave = null, TimeSpan? arrival = null)
    {
        ArgumentNullException.ThrowIfNull(random);
        _scheduled = scheduled;
        _random = random;
        _due = scheduled == "roaming" ? (firstWave?.TotalSeconds ?? 36) + 12 + random.NextInt(16) : 14 + random.NextInt(10);
        _due = arrival?.TotalSeconds ?? _due;
        Next = ChooseVisitor();
    }

    /// <summary>Gets the active visitor.</summary>
    public RoamingCreature? Creature { get; private set; }

    /// <summary>Gets the next visitor to preload before its approach.</summary>
    public RoamingCreature? Next { get; private set; }

    /// <summary>Gets the last revision of the creature and its affected squares.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets the current pose and response window.</summary>
    public VisitPhase Phase { get; private set; }

    /// <summary>Gets its place on the board.</summary>
    public TilePosition Position { get; private set; }

    /// <summary>Gets marked spaces, which are also described in the HUD.</summary>
    public IReadOnlyList<TilePosition> Marks => _marks;

    /// <summary>Gets remaining visitor health, when words damage it.</summary>
    public int Health => _health;

    /// <summary>Gets the number of seconds until the next action.</summary>
    public int Seconds => double.IsFinite(_due) ? Math.Max(0, (int)Math.Ceiling(_due - _time)) : 0;

    /// <summary>Gets the fraction of the entrance or departure animation.</summary>
    public double Travel => Phase switch
    {
        VisitPhase.Approach => Math.Clamp(1 - ((_due - _time) / 2), 0, 1),
        VisitPhase.Leaving => Math.Clamp(1 - ((_due - _time) / 1.25), 0, 1),
        _ => 1,
    };

    /// <summary>Gets a value indicating whether the Sloth slows the running game.</summary>
    public bool IsSlowing => Creature?.Family == "sloth" && Phase == VisitPhase.Active;

    /// <summary>Gets a value indicating whether hidden letters can be seen.</summary>
    public bool RevealsLetters => Creature?.Family == "owl" && Phase == VisitPhase.Active;

    /// <summary>Gets a value indicating whether a light exposed a prowling panther.</summary>
    public bool PantherVisible => _revealed && Creature?.Family == "panther";

    /// <summary>Gets a value indicating whether the last visitor's flames or shredded tiles remain.</summary>
    public bool HasResidualEffects => _flames.Count != 0 || _shredded.Count != 0;

    /// <summary>Checks for an active five-second flame on a tile, following its identity through cascades.</summary>
    /// <param name="id">Tile id.</param>
    /// <returns>Whether the tile currently gives a flame-word bonus.</returns>
    public bool Burns(int id) => _flames.ContainsKey(id);

    /// <summary>Checks whether a panther shredded this tile.</summary>
    /// <param name="id">Tile identity.</param>
    /// <returns>Whether its five-second recovery is still running.</returns>
    public bool Shredded(int id) => _shredded.ContainsKey(id);

    /// <summary>Splits a play-clock tick exactly at the next encounter action.</summary>
    /// <param name="elapsed">The unconsumed tick.</param>
    /// <returns>The playable step.</returns>
    internal TimeSpan LimitStep(TimeSpan elapsed)
    {
        double next = IsSlowing ? Math.Min(_due, _nextCrawl) : _due;
        foreach (double deadline in _flames.Values)
        {
            next = Math.Min(next, deadline);
        }

        foreach (double deadline in _shredded.Values)
        {
            next = Math.Min(next, deadline);
        }

        return double.IsFinite(next) && next - _time < elapsed.TotalSeconds
            ? TimeSpan.FromTicks(Math.Max(1, (long)Math.Round((next - _time) * TimeSpan.TicksPerSecond)))
            : elapsed;
    }

    /// <summary>Advances the encounter and applies a due board action.</summary>
    /// <param name="elapsed">Elapsed play time.</param>
    /// <param name="board">The live board.</param>
    /// <param name="combo">The live combo.</param>
    /// <param name="notices">Receives player feedback.</param>
    /// <param name="moves">Receives board movement for rendering.</param>
    /// <param name="shield">One shared charge protecting the stage.</param>
    internal void Advance(TimeSpan elapsed, ArcadeBoard board, ComboMeter combo, List<VisitNotice> notices, List<TileMove> moves, ref bool shield)
    {
        _time += elapsed.TotalSeconds;
        foreach (int id in _flames.Where(pair => pair.Value <= _time + 0.000001).Select(pair => pair.Key).ToArray())
        {
            _flames.Remove(id);
            Revision++;
            if (board.TryFind(id, out TilePosition square))
            {
                Place(board, square, "ash", replace: true);
            }
        }

        foreach (int id in _shredded.Where(pair => pair.Value <= _time + 0.000001).Select(pair => pair.Key).ToArray())
        {
            _shredded.Remove(id);
            Revision++;
            if (board.TryFind(id, out TilePosition square) && board.TileAt(square).Has("hole"))
            {
                Clear(board, square);
            }
        }

        if (IsSlowing && _time + 0.000001 >= _nextCrawl && _time < _due)
        {
            if (Position.Column + _crawlDirection < 0 || Position.Column + _crawlDirection >= board.Columns)
            {
                _crawlDirection = -_crawlDirection;
            }

            board.SetCover(Position, false);
            _occupied.Remove(Position);
            Position = new TilePosition(0, Position.Column + _crawlDirection);
            Cover(board, [Position]);
            _marks[0] = Position;
            _nextCrawl += 5;
            Revision++;
        }

        if (_time + 0.000001 < _due)
        {
            return;
        }

        Revision++;
        switch (Phase)
        {
            case VisitPhase.Away:
                Arrive(board, notices);
                break;
            case VisitPhase.Approach:
                Activate(board, notices, moves);
                break;
            case VisitPhase.Active:
                Act(board, combo, notices, moves, ref shield);
                break;
            case VisitPhase.Staggered when Creature?.Family == "dragon" && _attacks < 2 && _health > 0:
            case VisitPhase.Strike when Creature?.Family == "dragon" && _attacks < 2 && _health > 0:
                MarkLine(board);
                Phase = VisitPhase.Active;
                _due = _time + 3;
                notices.Add(Notice("A second breath is coming."));
                break;
            case VisitPhase.Staggered:
            case VisitPhase.Strike:
                Leave(board, notices, "The visitor heads on.");
                break;
            case VisitPhase.Leaving:
                Creature = null;
                Phase = VisitPhase.Away;
                _marks.Clear();
                _due = _scheduled == "roaming" ? _time + 55 + _random.NextInt(35) : double.PositiveInfinity;
                Next = _scheduled == "roaming" ? ChooseVisitor() : null;
                break;
        }
    }

    private static ArcadeCounterEvent Total(string id, int count = 1) => new(id, CounterKind.Total, count);

    private static bool Place(ArcadeBoard board, TilePosition square, string id, bool replace = false)
    {
        ArcadeTile tile = board.TileAt(square);
        if (tile.Modifier is not null && !replace)
        {
            return false;
        }

        TileModifier modifier = ModifierCatalog.Default.Get(id);
        board.Replace(square, tile with { Modifier = modifier, ModifierState = modifier.InitialState });
        return true;
    }

    private static void Clear(ArcadeBoard board, TilePosition square) => board.Replace(square, board.TileAt(square) with { Modifier = null, ModifierState = default });

    private void Arrive(ArcadeBoard board, List<VisitNotice> notices)
    {
        Creature = Next ?? throw new InvalidOperationException("The scheduled visitor is missing.");
        Next = null;

        Phase = VisitPhase.Approach;
        Position = Pick(board);
        if (Creature.Family == "dragon")
        {
            Position = new TilePosition(Math.Min(Position.Row, board.Rows - 2), Math.Min(Position.Column, board.Columns - 2));
        }
        else if (Creature.Family == "sloth")
        {
            Position = new TilePosition(0, Position.Column);
        }
        else if (Creature.Family == "raccoon")
        {
            foreach (TilePosition square in board.Positions.Where(p => board.TileAt(p).Modifier?.Id is "coin" or "gem").Take(1))
            {
                Position = square;
            }
        }

        _marks.Clear();
        _marks.Add(Position);
        _arrived = _time;
        _creditedSeconds = 0;
        _due = _time + 2;
        _attacks = 0;
        _loot = 0;
        _stolenGems = 0;
        _revealed = false;
        _burned = 0;
        _health = Creature.Family switch { "dragon" => 8, "golem" => 5, _ => 0 };
        notices.Add(Notice($"{Creature.Name} is approaching."));
    }

    private void Activate(ArcadeBoard board, List<VisitNotice> notices, List<TileMove> moves)
    {
        Phase = VisitPhase.Active;
        _due = _time + 7;
        switch (Creature!.Family)
        {
            case "dragon":
                Cover(board, board.Positions.Where(p => p.Row >= Position.Row && p.Row <= Position.Row + 1 && p.Column >= Position.Column && p.Column <= Position.Column + 1));
                MarkLine(board);
                _due = _time + 3;
                break;
            case "sloth":
                Cover(board, [Position]);
                _due = _time + 20;
                _nextCrawl = _time + 5;
                _crawlDirection = Position.Column == board.Columns - 1 ? -1 : 1;
                break;
            case "mole":
                moves.AddRange(board.Cycle([Position, Pick(board, Position)]));
                Cover(board, [Position]);
                _due = _time + 10;
                break;
            case "spider":
                MarkArea(board);
                foreach (TilePosition square in _marks)
                {
                    Place(board, square, "web");
                }

                TilePosition end = board.Positions.Where(p => board.CanTrace(p) && !p.IsAdjacentTo(Position) && p != Position)
                    .OrderByDescending(p => Math.Abs(p.Row - Position.Row) + Math.Abs(p.Column - Position.Column)).FirstOrDefault();
                if (board.CanTrace(Position) && !Position.IsAdjacentTo(end) && Position != end)
                {
                    board.Bridge = (Position, end);
                    _marks.Clear();
                    _marks.AddRange([Position, end]);
                }

                _due = _time + 22;
                break;
            case "snake":
            case "toucan":
                _marks.Clear();
                _marks.Add(Position);
                _marks.AddRange(board.NeighborsOf(Position).Where(board.CanTrace).Take(2));
                _due = _time + 12;
                break;
            case "ants":
            case "raccoon":
                _due = _time + 1.5;
                break;
            case "bats":
                MarkArea(board);
                _due = _time + 10;
                break;
            case "sandworm":
                _marks.Clear();
                _marks.AddRange(board.Positions.Where(p => p.Column == Position.Column));
                _due = _time + 4;
                break;
            case "phoenix":
                _marks.Clear();
                _marks.AddRange(board.Positions.Where(p => board.TileAt(p).Has("ash")));
                foreach (TilePosition square in _marks)
                {
                    Place(board, square, "gold", replace: true);
                }

                if (_marks.Count == 0)
                {
                    _marks.Add(Position);
                    Place(board, Position, "gold", replace: true);
                }

                break;
            case "owl":
                _due = _time + 10;
                break;
        }

        VisitNotice active = Notice(Creature.Tip);
        notices.Add(Creature.Family == "phoenix" && _marks.Count >= 5 ? active with { Counters = [Total("phoenix.big-rebirths")] } : active);
    }

    private void Act(ArcadeBoard board, ComboMeter combo, List<VisitNotice> notices, List<TileMove> moves, ref bool shield)
    {
        _attacks++;
        switch (Creature!.Family)
        {
            case "dragon":
                if (!shield)
                {
                    _burned += _marks.Count;
                    foreach (TilePosition square in _marks)
                    {
                        if (Creature.Id == "dragon")
                        {
                            _flames[board.TileAt(square).Id] = _time + 5;
                        }
                        else
                        {
                            string modifier = Creature.Id switch { "frost-dragon" => "frozen", "storm-drake" => "lightning", "bone-wyrm" => "curse", _ => "black-hole" };
                            Place(board, square, modifier);
                        }
                    }
                }

                if (shield)
                {
                    shield = false;
                    Phase = VisitPhase.Staggered;
                    _due = _time + 1.25;
                    notices.Add(Notice("Shield blocked the breath") with { Blocked = true });
                    return;
                }

                break;
            case "panther":
                if (Place(board, Position, "hole"))
                {
                    _shredded[board.TileAt(Position).Id] = _time + 5;
                }

                combo.CountInvalidWord();
                break;
            case "yeti":
                foreach (TilePosition square in board.NeighborsOf(Position).Prepend(Position).Take(3))
                {
                    Place(board, square, "frozen");
                }

                break;
            case "snake":
                foreach (TilePosition square in _marks)
                {
                    Place(board, square, "locked");
                }

                break;
            case "golem":
                moves.AddRange(board.Cycle(board.NeighborsOf(Position)));
                break;
            case "monkey":
            case "ufo":
                moves.AddRange(board.Cycle([Position, Pick(board, Position)]));
                break;
            case "sandworm":
                Cover(board, _marks);
                moves.AddRange(board.Cycle(_marks));
                break;
            case "ants":
            case "raccoon":
                if (Creature.Family == "ants")
                {
                    Reroll(board, Position);
                }
                else if (board.TileAt(Position).Modifier?.Id is "coin" or "gem")
                {
                    _stolenGems += board.TileAt(Position).Has("gem") ? 1 : 0;
                    Clear(board, Position);
                    _loot++;
                }

                if (_attacks < board.Columns)
                {
                    Position = new TilePosition(Position.Row, (Position.Column + 1) % board.Columns);
                    _marks[0] = Position;
                    _due = _time + 1;
                    notices.Add(Notice(Creature.Tip));
                    return;
                }

                break;
            default:
                Leave(board, notices, $"{Creature.Name} heads home.");
                return;
        }

        Phase = VisitPhase.Strike;
        _due = _time + (Creature.Family == "sandworm" ? 3 : 1.25);
        notices.Add(Notice($"{Creature.Name} struck the marked spaces."));
    }

    private TilePosition Pick(ArcadeBoard board, TilePosition? except = null)
    {
        TilePosition[] choices = [.. board.Positions.Where(p => p != except && board.CanTrace(p) && board.TileAt(p).Modifier is null)];
        if (choices.Length == 0)
        {
            choices = [.. board.Positions.Where(p => p != except && board.CanTrace(p))];
        }

        return choices.Length > 0 ? choices[_random.NextInt(choices.Length)] : board.Positions.First(p => p != except);
    }

    private void Cover(ArcadeBoard board, IEnumerable<TilePosition> positions)
    {
        foreach (TilePosition square in positions.Where(_occupied.Add))
        {
            board.SetCover(square, true);
        }
    }

    private void MarkLine(ArcadeBoard board)
    {
        int[] openRows = [.. Enumerable.Range(0, board.Rows).Where(row => row != Position.Row && row != Position.Row + 1)];
        int row = openRows[(Position.Row + _attacks) % openRows.Length];
        _marks.Clear();
        _marks.AddRange(board.Positions.Where(p => p.Row == row));
    }

    private void MarkArea(ArcadeBoard board)
    {
        _marks.Clear();
        _marks.Add(Position);
        _marks.AddRange(board.NeighborsOf(Position));
    }

    private VisitNotice Notice(string text) => new(Creature!, Phase, text) { Number = ++_number };

    private void Reroll(ArcadeBoard board, TilePosition square)
    {
        ArcadeTile tile = board.TileAt(square);
        string[] faces = [.. board.Dice[tile.Die].Faces.Where(face => face.Length > 0 && face != tile.Face)];
        if (faces.Length > 0)
        {
            board.Replace(square, tile with { Face = faces[_random.NextInt(faces.Length)] });
        }
    }

    private RoamingCreature ChooseVisitor() => _scheduled == "roaming"
        ? RoamingCreature.All[_random.NextInt(RoamingCreature.All.Count)]
        : RoamingCreature.Find(_scheduled) ?? throw new InvalidOperationException($"Unknown roaming creature '{_scheduled}'.");
}
