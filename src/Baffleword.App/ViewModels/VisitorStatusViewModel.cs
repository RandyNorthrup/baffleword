// <copyright file="VisitorStatusViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Avalonia;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>Places a visiting creature below the letters and its counterplay in the left status rail.</summary>
public sealed class VisitorStatusViewModel : ViewModelBase
{
    private RoamingCreature? _creature;
    private VisitorArt? _art;
    private string _hint = string.Empty;
    private string _clock = string.Empty;
    private string? _sheet;
    private SpriteClip _clip;
    private BossAct? _act;
    private BossAct? _impact;
    private Rect _impactBounds;
    private TimeSpan _impactUntil;
    private TimeSpan _feedingUntil;
    private TimeSpan _hurtUntil;
    private int _poseNumber;
    private TilePosition? _lastSquare;
    private TilePosition _fromSquare;
    private TimeSpan _movedAt;
    private double _x;
    private double _y;
    private double _size;
    private Point _start;
    private Point _end;
    private bool _bridge;
    private double _health;

    /// <summary>Gets a value indicating whether the visitor is on screen.</summary>
    public bool Active => _creature is not null;

    /// <summary>Gets the name for the rail.</summary>
    public string Name => _creature?.Name ?? string.Empty;

    /// <summary>Gets the current action or counterplay.</summary>
    public string Hint { get => _hint; private set => SetProperty(ref _hint, value); }

    /// <summary>Gets the timer and remaining health.</summary>
    public string Clock { get => _clock; private set => SetProperty(ref _clock, value); }

    /// <summary>Gets remaining health as a share of this visitor's starting health.</summary>
    public double HealthShare
    {
        get
        {
            return _health;
        }

        private set
        {
            if (SetProperty(ref _health, value))
            {
                OnPropertyChanged(nameof(HasHealth));
            }
        }
    }

    /// <summary>Gets a value indicating whether this visitor has health to show.</summary>
    public bool HasHealth => HealthShare > 0;

    /// <summary>Gets the active animation sheet.</summary>
    public string? Sheet { get => _sheet; private set => SetProperty(ref _sheet, value); }

    /// <summary>Gets the sheet the visitor's size is fitted by, so it keeps its size as it arrives, acts and leaves.</summary>
    public string? SizedBy => _art?.Active;

    /// <summary>Gets the action sequence.</summary>
    public SpriteClip Clip { get => _clip; private set => SetProperty(ref _clip, value); }

    /// <summary>Gets the character action drawn within the visitor's own box.</summary>
    public BossAct? Act { get => _act; private set => SetProperty(ref _act, value); }

    /// <summary>Gets a short secondary action, such as a flame jet or a returning letter.</summary>
    public BossAct? Impact { get => _impact; private set => SetProperty(ref _impact, value); }

    /// <summary>Gets the space occupied by that action inside the board.</summary>
    public Rect ImpactBounds { get => _impactBounds; private set => SetProperty(ref _impactBounds, value); }

    /// <summary>Gets the sprite's left coordinate on the board.</summary>
    public double X { get => _x; private set => SetProperty(ref _x, value); }

    /// <summary>Gets the sprite's top coordinate on the board.</summary>
    public double Y { get => _y; private set => SetProperty(ref _y, value); }

    /// <summary>Gets the sprite's size on the board.</summary>
    public double Size { get => _size; private set => SetProperty(ref _size, value); }

    /// <summary>Gets a value indicating whether the spider has made a bridge.</summary>
    public bool HasBridge { get => _bridge; private set => SetProperty(ref _bridge, value); }

    /// <summary>Gets the silk bridge's start.</summary>
    public Point BridgeStart { get => _start; private set => SetProperty(ref _start, value); }

    /// <summary>Gets the silk bridge's end.</summary>
    public Point BridgeEnd { get => _end; private set => SetProperty(ref _end, value); }

    /// <summary>Updates the pose and rail from the same clock as the board.</summary>
    /// <param name="session">Current stage.</param>
    /// <param name="visit">The director for this actor.</param>
    /// <param name="tile">Face width.</param>
    /// <param name="gap">Space between faces.</param>
    /// <param name="reduced">Whether travel animation is reduced.</param>
    /// <param name="notice">A new action, when one occurred.</param>
    public void Update(ArcadeSession session, RoamingVisit? visit, double tile, double gap, bool reduced, VisitNotice? notice)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (_creature != visit?.Creature)
        {
            _creature = visit?.Creature;
            _art = _creature is null ? null : VisitorArt.For(_creature);
            _lastSquare = null;
            Impact = null;
            _feedingUntil = TimeSpan.Zero;
            _hurtUntil = TimeSpan.Zero;
            Hint = _creature?.Tip ?? string.Empty;
            OnPropertyChanged(nameof(Active));
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(SizedBy));
        }

        HealthShare = visit?.Creature?.Family switch { "dragon" => Math.Clamp(visit.Health / 8d, 0, 1), "golem" => Math.Clamp(visit.Health / 5d, 0, 1), _ => 0 };
        HasBridge = session.Board.Bridge is not null;
        if (_creature is null || visit is null || _art is null)
        {
            Sheet = null;
            Act = null;
            return;
        }

        if (notice is not null)
        {
            Hint = notice.Phase is VisitPhase.Approach or VisitPhase.Active && notice.Points == 0 ? ShortHint(_creature) : notice.Text;
        }

        string action = visit.Phase switch
        {
            VisitPhase.Approach => "Arrives",
            VisitPhase.Active when _creature.Family == "dragon" && visit.Marks.Count > 0 => $"Row {visit.Marks[0].Row + 1} breath",
            VisitPhase.Active when _creature.Family == "panther" => "Pounces",
            VisitPhase.Active when _creature.Family is "sloth" or "owl" or "fairy" or "spider" => "Leaves",
            VisitPhase.Active => "Next action",
            VisitPhase.Staggered => "Staggered",
            VisitPhase.Strike => "Recovering",
            _ => "Leaving",
        };
        Clock = visit.Health > 0 ? $"{action} · {visit.Seconds}s · {visit.Health} HP" : $"{action} · {visit.Seconds}s";
        (string sheet, SpriteClip clip) = _art.Pose(visit.Phase);
        if (notice?.Counters.Any(counter => counter.CounterId == "sloth.fed") == true)
        {
            _feedingUntil = session.Timer.Elapsed + TimeSpan.FromSeconds(1.3);
        }

        if (notice?.Hit == true)
        {
            _hurtUntil = session.Timer.Elapsed + TimeSpan.FromSeconds(0.45);
        }

        if (_creature.Id == "dragon" && (visit.Phase == VisitPhase.Staggered || session.Timer.Elapsed < _hurtUntil))
        {
            (sheet, clip) = ("dragon_hurt", SpriteClip.Once);
        }
        else if (_creature.Id == "sloth" && session.Timer.Elapsed < _feedingUntil)
        {
            (sheet, clip) = ("sloth_eat", SpriteClip.Once);
        }
        else if (_creature.Id == "dragon" && visit.Phase == VisitPhase.Approach && visit.Travel > 0.58)
        {
            (sheet, clip) = ("dragon_landing", SpriteClip.Once);
        }

        if (visit.PantherVisible && visit.Phase == VisitPhase.Active)
        {
            sheet = "panther_hiss_retreat";
            clip = SpriteClip.Range(0, 0);
        }

        if (Act is null || Sheet != sheet || Clip != clip)
        {
            Sheet = sheet;
            Clip = clip;
            Act = new BossAct(BossActKind.Idle, sheet, clip, ++_poseNumber, 0);
        }

        double step = tile + gap;
        Size = tile * (_creature.Family == "dragon" ? 1.9 : 1.12);
        double boardSize = (step * session.Board.Columns) - gap;
        Point Center(TilePosition square) => new((square.Column * step) + (tile / 2), (square.Row * step) + (tile / 2));
        Point center = Center(visit.Position);
        if (_lastSquare != visit.Position)
        {
            _fromSquare = _lastSquare ?? visit.Position;
            _lastSquare = visit.Position;
            _movedAt = session.Timer.Elapsed;
        }

        if (!reduced && visit.Phase == VisitPhase.Active && _creature.Family is "sloth" or "ants" or "raccoon")
        {
            double seconds = _creature.Family == "sloth" ? 1.4 : 0.28;
            double progress = Math.Clamp((session.Timer.Elapsed - _movedAt).TotalSeconds / seconds, 0, 1);
            double ease = progress * progress * (3 - (2 * progress));
            Point from = Center(_fromSquare);
            center = new Point(from.X + ((center.X - from.X) * ease), from.Y + ((center.Y - from.Y) * ease));
        }

        if (_creature.Family == "dragon" && visit.Phase is VisitPhase.Approach or VisitPhase.Active or VisitPhase.Strike or VisitPhase.Staggered)
        {
            center += new Vector(step / 2, step / 2);
        }

        double left = Math.Clamp(center.X - (Size / 2), 0, boardSize - Size);
        X = !reduced && visit.Phase == VisitPhase.Approach ? (-Size * (1 - visit.Travel)) + (left * visit.Travel) : left;
        if (!reduced && visit.Phase == VisitPhase.Leaving)
        {
            X = left + ((boardSize - left) * visit.Travel);
        }

        Y = Math.Clamp(center.Y - (Size / 2), 0, boardSize - Size);
        if (session.Timer.Elapsed >= _impactUntil)
        {
            Impact = null;
        }

        if (notice is not null && !reduced)
        {
            string? effect = (notice.Creature.Id, notice.Phase) switch
            {
                ("dragon", _) when notice.Hit || notice.Blocked => null,
                ("dragon", VisitPhase.Approach) => "dragon_wing_shadow",
                ("dragon", VisitPhase.Active) => "dragon_landing_dust_back",
                ("dragon", VisitPhase.Strike) => "dragon_flame_jet",
                ("dragon", VisitPhase.Leaving) => "dragon_landing_dust",
                ("mole", VisitPhase.Approach) => "mole_trail_decal",
                ("mole", VisitPhase.Leaving) when notice.Points > 0 => "mole_letter_return",
                ("panther", VisitPhase.Strike) => "panther_claw_slash",
                ("spider", VisitPhase.Active) when notice.Hit => "spider_web_3x3_damaged",
                ("spider", VisitPhase.Active) => "spider_web_3x3",
                ("spider", VisitPhase.Leaving) => "spider_web_3x3_broken",
                ("sloth", VisitPhase.Approach) => "sloth_vine_segment",
                _ => null,
            };
            if (effect is not null)
            {
                Impact = new BossAct(BossActKind.Idle, effect, SpriteClip.Once, ++_poseNumber, 0);
                ImpactBounds = effect == "dragon_flame_jet" && visit.Marks.Count > 0
                    ? new Rect(0, visit.Marks[0].Row * step, boardSize, tile)
                    : new Rect(left, Y, Size, Size);
                _impactUntil = session.Timer.Elapsed + TimeSpan.FromSeconds(0.9);
            }
        }

        if (session.Board.Bridge is { } bridge)
        {
            BridgeStart = Center(bridge.First);
            BridgeEnd = Center(bridge.Second);
        }
    }

    private static string ShortHint(RoamingCreature creature) => creature.Family switch
    {
        "dragon" => "Seven letters interrupt its breath.",
        "sloth" => "Half-speed clock. Food extends the visit.",
        "mole" => "Trace beside the mound.",
        "spider" => "Trace between the silk endpoints.",
        "snake" or "toucan" => "Trace the marked spaces.",
        "yeti" => "Five letters stop its throw.",
        "sandworm" => "Use the column or spell QUAKE.",
        "golem" => "Words wear down its armor.",
        "bats" => "Use LIGHT or a Lantern.",
        "phoenix" => "Trace the reborn Gold.",
        "owl" => "Hidden letters are revealed.",
        _ => "Trace through its marked space.",
    };
}
