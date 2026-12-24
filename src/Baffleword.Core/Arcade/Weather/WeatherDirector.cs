// <copyright file="WeatherDirector.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// Plays a session's weather on its own random stream (<see cref="ArcadeSeeds.WeatherStream"/>):
/// each scheduled event is announced <see cref="WeatherTuning.AnnounceLead"/> before it starts, then plays its moments
/// (a Blizzard's frost, an Eruption's lava bombs, a Thunderstorm's strikes, a Wind Gust's turns, a Flood's rises) at the
/// play times they fall on, in order, so the same seed and moves give the same weather. The water a Flood raises stays
/// when it ends, until words or a Pump drain it.
/// </summary>
/// <remarks>
/// The director only decides; the session applies what it returns: the board changes as modifier effects (lava, ice and
/// lightning placed on plain tiles above the water, faces turned), the water as <see cref="WaterChangedEffect"/>, and
/// Golden Hour by its spawn table while <see cref="IsGoldenHour"/> holds. A Wind Gust picks its line as it is announced,
/// so the screen can mark it; a Thunderstorm draws its number of strikes as it starts.
/// </remarks>
public sealed class WeatherDirector
{
    private readonly WeatherTuning _tuning;
    private readonly IRandomSource _random;
    private readonly List<Due> _due = [];
    private readonly List<WeatherKind> _active = [];
    private readonly List<WeatherNotice> _cancelled = [];
    private IReadOnlyList<int>? _rod;
    private int _sequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="WeatherDirector"/> class.
    /// </summary>
    /// <param name="tuning">The weather's numbers.</param>
    /// <param name="random">The session's weather stream.</param>
    public WeatherDirector(WeatherTuning tuning, IRandomSource random)
    {
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    private enum Moment
    {
        Announce,
        Start,
        Frost,
        LavaBomb,
        Strike,
        Turn,
        Rise,
        Regional,
        End,
    }

    /// <summary>Gets a value indicating whether Golden Hour is on.</summary>
    public bool IsGoldenHour => _active.Contains(WeatherKind.GoldenHour);

    /// <summary>Gets the events playing now, in the order they started.</summary>
    public IReadOnlyList<WeatherKind> Active => _active;

    /// <summary>Gets the next scheduled warning, effect or end on the weather clock.</summary>
    public TimeSpan? NextMoment => _due.Count == 0 ? null : _due.Min(moment => moment.At);

    /// <summary>
    /// Gets the tiles a Lightning Rod picked for the next Thunderstorm, by id, until that storm starts and takes them.
    /// </summary>
    public IReadOnlyList<int>? LightningRod => _rod;

    /// <summary>Stops one active or upcoming event, including already queued ticks of that event.</summary>
    /// <param name="kind">Event kind.</param>
    /// <param name="activeOnly">Whether only weather already playing can be canceled.</param>
    /// <returns>Whether a scheduled event was stopped.</returns>
    public bool CancelNext(WeatherKind kind, bool activeOnly = false)
    {
        if (activeOnly && !_active.Contains(kind))
        {
            return false;
        }

        Planned? next = _due.Where(due => due.Planned.Kind == kind).MinBy(due => due.Planned.Start)?.Planned;
        if (next is null)
        {
            return false;
        }

        _due.RemoveAll(due => ReferenceEquals(due.Planned, next));
        _active.Remove(kind);
        _cancelled.Add(new WeatherNotice(kind, WeatherPhase.Ended, next.Start, next.Line));
        return true;
    }

    /// <summary>
    /// Sets the tiles the next Thunderstorm strikes (a Lightning Rod): that storm strikes each of them in turn, and only
    /// them.
    /// </summary>
    /// <param name="tileIds">The tiles, by id, in the order picked.</param>
    public void SetLightningRod(IReadOnlyList<int> tileIds)
    {
        ArgumentNullException.ThrowIfNull(tileIds);
        _rod = [.. tileIds];
    }

    /// <summary>
    /// Schedules events, their times counted from a play time.
    /// </summary>
    /// <param name="schedule">The events, each with its start.</param>
    /// <param name="offset">The play time the schedule's times count from (0 for a level; a wave's start in Endless).</param>
    public void Schedule(IEnumerable<WeatherSchedule> schedule, TimeSpan offset)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        foreach (WeatherSchedule entry in schedule)
        {
            var planned = new Planned(entry.Kind, offset + entry.At, offset + entry.At + _tuning.LengthOf(entry.Kind));
            Enqueue(planned.Start - _tuning.LeadOf(entry.Kind), planned, Moment.Announce);
            Enqueue(planned.Start, planned, Moment.Start);
            switch (entry.Kind)
            {
                case WeatherKind.Blizzard:
                    for (TimeSpan at = _tuning.BlizzardFrostInterval; at <= planned.Length; at += _tuning.BlizzardFrostInterval)
                    {
                        Enqueue(planned.Start + at, planned, Moment.Frost);
                    }

                    break;
                case WeatherKind.Eruption:
                    for (int i = 0; i < _tuning.EruptionBombs; i++)
                    {
                        TimeSpan at = _tuning.EruptionBombs == 1 ? TimeSpan.Zero : planned.Length * i / (_tuning.EruptionBombs - 1);
                        Enqueue(planned.Start + at, planned, Moment.LavaBomb);
                    }

                    break;
                case WeatherKind.Flood:
                    for (TimeSpan at = TimeSpan.Zero; at < planned.Length; at += _tuning.FloodRiseInterval)
                    {
                        Enqueue(planned.Start + at, planned, Moment.Rise);
                    }

                    break;
                case WeatherKind.Monsoon:
                    Enqueue(planned.Start, planned, Moment.Rise);
                    Enqueue(planned.Start + (planned.Length / 2), planned, Moment.Regional);
                    break;
                case WeatherKind.Sandstorm:
                case WeatherKind.Eclipse:
                case WeatherKind.MeteorShower:
                case WeatherKind.Earthquake:
                case WeatherKind.Tornado:
                case WeatherKind.Heatwave:
                case WeatherKind.Riptide:
                case WeatherKind.Fireworks:
                case WeatherKind.PowerSurge:
                    Enqueue(planned.Start, planned, Moment.Regional);
                    Enqueue(planned.Start + (planned.Length / 2), planned, Moment.Regional);
                    break;
                default:
                    break;
            }

            Enqueue(planned.End, planned, Moment.End);
        }
    }

    /// <summary>
    /// Plays the weather up to a play time: every announcement, start, moment and end due by then, in order.
    /// </summary>
    /// <param name="now">The session's play time now.</param>
    /// <param name="board">The board the moments land on.</param>
    /// <param name="waterRows">The rows under water now.</param>
    /// <returns>The notices and the board changes, in the order they fall.</returns>
    public WeatherStep Advance(TimeSpan now, ArcadeBoard board, int waterRows)
    {
        ArgumentNullException.ThrowIfNull(board);
        List<WeatherNotice> notices = [.. _cancelled];
        _cancelled.Clear();
        var effects = new List<WeatherEffect>();
        var placed = new HashSet<TilePosition>();
        int water = waterRows;
        while (Next(now) is { } due)
        {
            Planned planned = due.Planned;
            switch (due.What)
            {
                case Moment.Announce:
                    if (planned.Kind == WeatherKind.WindGust)
                    {
                        bool isRow = _random.NextInt(2) == 0;
                        planned.Line = new WeatherLine(isRow, _random.NextInt(isRow ? board.Rows : board.Columns));
                        IReadOnlyList<TilePosition> squares = planned.Line.SquaresOn(board);
                        for (int i = 0; i < squares.Count; i++)
                        {
                            Enqueue(planned.Start + (planned.Length * i / squares.Count), planned, Moment.Turn, i);
                        }
                    }

                    notices.Add(new WeatherNotice(planned.Kind, WeatherPhase.Announced, planned.Start, planned.Line));
                    break;
                case Moment.Start:
                    _active.Add(planned.Kind);
                    if (planned.Kind == WeatherKind.BoardTurn)
                    {
                        effects.Add(new WeatherEffect(planned.Kind, new BoardTurnEffect()));
                    }

                    if (planned.Kind == WeatherKind.Thunderstorm)
                    {
                        // The number is drawn either way, so a Lightning Rod leaves the stream's later draws as they were.
                        // Under a rod the storm strikes each tile picked once, and only those.
                        int strikes = _tuning.ThunderstormFewestStrikes + _random.NextInt(_tuning.ThunderstormMostStrikes - _tuning.ThunderstormFewestStrikes + 1);
                        if (_rod is { Count: > 0 } picked)
                        {
                            planned.Rod = new Queue<int>(picked);
                            strikes = picked.Count;
                            _rod = null;
                        }

                        for (int i = 0; i < strikes; i++)
                        {
                            Enqueue(planned.Start + (planned.Length * (i + 1) / (strikes + 1)), planned, Moment.Strike);
                        }
                    }

                    notices.Add(new WeatherNotice(planned.Kind, WeatherPhase.Started, planned.Start, planned.Line));
                    break;
                case Moment.End:
                    _active.Remove(planned.Kind);
                    notices.Add(new WeatherNotice(planned.Kind, WeatherPhase.Ended, planned.Start, planned.Line));
                    break;
                case Moment.Frost:
                    AddPlaced(effects, placed, planned.Kind, board, water, FrozenModifier.ModifierId);
                    break;
                case Moment.LavaBomb:
                    AddPlaced(effects, placed, planned.Kind, board, water, LavaModifier.ModifierId);
                    break;
                case Moment.Strike when planned.Rod is { } rod:
                    AddRodStrike(effects, placed, rod, board, water);
                    break;
                case Moment.Strike:
                    AddPlaced(effects, placed, planned.Kind, board, water, LightningModifier.ModifierId);
                    break;
                case Moment.Turn:
                    TilePosition square = planned.Line!.SquaresOn(board)[due.Index];
                    ArcadeTile tile = board.TileAt(square);
                    if (!tile.IsWildcard && TileFaces.Other(board, tile, _random) is { } face)
                    {
                        effects.Add(new WeatherEffect(planned.Kind, new ChangeFaceEffect(square, face)));
                    }

                    break;
                case Moment.Regional:
                    Regional(planned.Kind, board, water, effects, placed);
                    break;
                case Moment.Rise:
                    if (water < board.Rows - 1)
                    {
                        effects.Add(new WeatherEffect(planned.Kind, new WaterChangedEffect(water, water + 1, board.Rows - 1)));
                        water++;
                    }

                    break;
                default:
                    break;
            }
        }

        return new WeatherStep(notices, effects);
    }

    /// <summary>
    /// Takes the tiles a waiting Lightning Rod picked, by id, for a boss's strike, which uses them up as a storm would.
    /// </summary>
    /// <returns>The tiles picked, or <see langword="null"/> when no rod waits.</returns>
    internal IReadOnlyList<int>? TakeLightningRod()
    {
        IReadOnlyList<int>? picked = _rod;
        _rod = null;
        return picked;
    }

    // A storm under a Lightning Rod strikes the next tile picked, where it is now, when it is still a plain tile above
    // the water; a tile gone or changed takes no strike. It draws nothing.
    private static void AddRodStrike(List<WeatherEffect> effects, HashSet<TilePosition> placed, Queue<int> rod, ArcadeBoard board, int water)
    {
        if (rod.TryDequeue(out int tileId) && board.TryFind(tileId, out TilePosition square) && square.Row < board.Rows - water
            && !placed.Contains(square) && TileFaces.IsPlain(board.TileAt(square)))
        {
            placed.Add(square);
            effects.Add(new WeatherEffect(WeatherKind.Thunderstorm, new PlaceModifierEffect(square, LightningModifier.ModifierId)));
        }
    }

    // A random plain tile above the water takes a modifier (one draw), when there is one. The board doesn't change until
    // the session applies the step, so a square placed earlier in the same step is no longer plain: a long step draws
    // from the same squares as short ticks would, and no placement lands on another.
    private void Regional(WeatherKind kind, ArcadeBoard board, int water, List<WeatherEffect> effects, HashSet<TilePosition> placed)
    {
        switch (kind)
        {
            case WeatherKind.Earthquake:
                var first = new TilePosition(_random.NextInt(board.Rows), _random.NextInt(board.Columns));
                IReadOnlyList<TilePosition> neighbors = board.NeighborsOf(first);
                effects.Add(new WeatherEffect(kind, new CycleTilesEffect([first, neighbors[_random.NextInt(neighbors.Count)]])));
                break;
            case WeatherKind.Tornado:
                int row = _random.NextInt(board.Rows - 2);
                int col = _random.NextInt(board.Columns - 2);
                TilePosition[] ring = [new(row, col), new(row, col + 1), new(row, col + 2), new(row + 1, col + 2), new(row + 2, col + 2), new(row + 2, col + 1), new(row + 2, col), new(row + 1, col)];
                effects.Add(new WeatherEffect(kind, new CycleTilesEffect(ring)));
                effects.Add(new WeatherEffect(kind, new CycleTilesEffect(ring)));
                break;
            case WeatherKind.Heatwave:
                foreach (TilePosition frozen in board.Positions.Where(p => board.TileAt(p).Has("frozen")).Take(2))
                {
                    effects.Add(new WeatherEffect(kind, new ClearModifierEffect(frozen)));
                }

                break;
            case WeatherKind.Riptide:
            case WeatherKind.Monsoon:
                effects.Add(new WeatherEffect(kind, CycleTilesEffect.Column(board, _random.NextInt(board.Columns))));
                break;
            case WeatherKind.Fireworks:
                AddPlaced(effects, placed, kind, board, water, "golden-ticket");
                AddPlaced(effects, placed, kind, board, water, "pie");
                break;
            case WeatherKind.MeteorShower:
                AddPlaced(effects, placed, kind, board, water, "stone");
                AddPlaced(effects, placed, kind, board, water, "star");
                break;
            case WeatherKind.Eclipse:
                AddPlaced(effects, placed, kind, board, water, "curse");
                break;
            case WeatherKind.Sandstorm:
                AddPlaced(effects, placed, kind, board, water, "quicksand");
                break;
            case WeatherKind.PowerSurge:
                AddPlaced(effects, placed, kind, board, water, "glitch");
                break;
            default:
                break;
        }
    }

    private void AddPlaced(List<WeatherEffect> effects, HashSet<TilePosition> placed, WeatherKind kind, ArcadeBoard board, int water, string modifierId)
    {
        TilePosition[] plain = [.. board.Positions.Where(square => square.Row < board.Rows - water && !placed.Contains(square) && TileFaces.IsPlain(board.TileAt(square)))];
        if (plain.Length > 0)
        {
            TilePosition square = plain[_random.NextInt(plain.Length)];
            placed.Add(square);
            effects.Add(new WeatherEffect(kind, new PlaceModifierEffect(square, modifierId)));
        }
    }

    private void Enqueue(TimeSpan at, Planned planned, Moment what, int index = 0) => _due.Add(new Due(at, _sequence++, planned, what, index));

    // The earliest moment due by now (ties in the order they were queued), taken off the queue.
    private Due? Next(TimeSpan now)
    {
        Due? next = null;
        foreach (Due due in _due)
        {
            if (due.At <= now && (next is null || due.At < next.At || (due.At == next.At && due.Sequence < next.Sequence)))
            {
                next = due;
            }
        }

        if (next is not null)
        {
            _due.Remove(next);
        }

        return next;
    }

    private sealed record Due(TimeSpan At, int Sequence, Planned Planned, Moment What, int Index);

    private sealed class Planned(WeatherKind kind, TimeSpan start, TimeSpan end)
    {
        public WeatherKind Kind { get; } = kind;

        public TimeSpan Start { get; } = start;

        public TimeSpan End { get; } = end;

        public TimeSpan Length => End - Start;

        public WeatherLine? Line { get; set; }

        public Queue<int>? Rod { get; set; }
    }
}
