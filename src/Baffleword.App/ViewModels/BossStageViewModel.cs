// <copyright file="BossStageViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>
/// The boss stage: the fight's presentation in the reserved region above the board. It says what the boss
/// plays (<see cref="Act"/>): its idle loop; when the countdown ends its telegraph, wound up then held; its attack; its hurt
/// on every word (restarting on frame 2 when words come faster); its enraged transition and loop from phase 2; its defeat,
/// to an empty frame. It shows the boss's name, HP and countdown, and whether the enraged aura glows behind the sheet (in
/// phase 2, on every sheet but the enraged one). The game's view model hands it the fight's notices and hits; the stage's
/// view plays the acts and reports when one ends and when an attack's impact frame comes.
/// </summary>
public sealed class BossStageViewModel : ViewModelBase
{
    /// <summary>The telegraph's held peak, looped until the attack.</summary>
    internal const string TelegraphHold = "hold_loop";

    /// <summary>The enraged sheet's loop, the idle in phase 2.</summary>
    internal const string EnragedLoop = "loop";

    private readonly BossFight _fight;
    private BossAct _act;
    private int _acts;
    private string _hpText = string.Empty;
    private double _hpShare = 1;
    private string _countdownText = string.Empty;
    private double _countdownShare = 1;
    private bool _isTelegraphing;
    private bool _isEnraged;
    private bool _isDefeated;

    /// <summary>
    /// Initializes a new instance of the <see cref="BossStageViewModel"/> class.
    /// </summary>
    /// <param name="fight">The fight.</param>
    /// <param name="art">The boss's sheets.</param>
    public BossStageViewModel(BossFight fight, BossArt art)
    {
        _fight = fight ?? throw new ArgumentNullException(nameof(fight));
        Art = art ?? throw new ArgumentNullException(nameof(art));
        _act = new BossAct(BossActKind.Idle, Art.Idle, SpriteClip.Loop, 0, 0);
        Update();
    }

    /// <summary>Raised when an attack's impact frame comes (the game's hit-stop, shake and board effect).</summary>
    public event EventHandler? Impact;

    /// <summary>Gets the boss's sheets.</summary>
    public BossArt Art { get; }

    /// <summary>Gets the squares the last attack changed, where its effect plays at the impact.</summary>
    public IReadOnlyList<TilePosition> StruckSquares { get; private set; } = [];

    /// <summary>Gets the attacks that land on the current animation’s impact frame.</summary>
    public IReadOnlyList<BossAttack> Strikes { get; private set; } = [];

    /// <summary>Gets the boss's name.</summary>
    public string Name => _fight.Boss.Name;

    /// <summary>Gets the catalog ID used for this boss's music and effects.</summary>
    public string BossId => _fight.Boss.Id;

    /// <summary>Gets what the boss plays now.</summary>
    public BossAct Act
    {
        get
        {
            return _act;
        }

        private set
        {
            if (SetProperty(ref _act, value))
            {
                OnPropertyChanged(nameof(ShowsAura));
            }
        }
    }

    /// <summary>Gets the boss's HP, as text: "4,200 / 6,000".</summary>
    public string HpText { get => _hpText; private set => SetProperty(ref _hpText, value); }

    /// <summary>Gets the boss's HP's share of its full HP, for its bar.</summary>
    public double HpShare { get => _hpShare; private set => SetProperty(ref _hpShare, value); }

    /// <summary>Gets an active riddle or tile counterplay prompt.</summary>
    public string Challenge => _fight.Challenge;

    /// <summary>Gets the countdown, as text: whole seconds to the next telegraph, or what the boss is about to do.</summary>
    public string CountdownText { get => _countdownText; private set => SetProperty(ref _countdownText, value); }

    /// <summary>Gets the countdown's share of the phase's countdown left, for its bar.</summary>
    public double CountdownShare { get => _countdownShare; private set => SetProperty(ref _countdownShare, value); }

    /// <summary>Gets a value indicating whether the boss telegraphs an attack now.</summary>
    public bool IsTelegraphing { get => _isTelegraphing; private set => SetProperty(ref _isTelegraphing, value); }

    /// <summary>Gets a value indicating whether the fight is in phase 2.</summary>
    public bool IsEnraged
    {
        get
        {
            return _isEnraged;
        }

        private set
        {
            if (SetProperty(ref _isEnraged, value))
            {
                OnPropertyChanged(nameof(ShowsAura));
            }
        }
    }

    /// <summary>Gets a value indicating whether the boss is beaten.</summary>
    public bool IsDefeated { get => _isDefeated; private set => SetProperty(ref _isDefeated, value); }

    /// <summary>Gets a value indicating whether the enraged aura glows behind the boss: in phase 2, on every sheet but the enraged one.</summary>
    public bool ShowsAura => IsEnraged && !IsDefeated && !string.Equals(Act.Sheet, Art.Enraged, StringComparison.Ordinal);

    /// <summary>
    /// Shows the fight as it stands: its HP and countdown.
    /// </summary>
    public void Update()
    {
        OnPropertyChanged(nameof(Challenge));
        int full = Math.Max(1, _fight.Boss.Hp);
        HpText = string.Create(CultureInfo.InvariantCulture, $"{_fight.Hp:N0} / {full:N0}");
        HpShare = Math.Clamp((double)_fight.Hp / full, 0, 1);
        IsTelegraphing = _fight.Stance == BossStance.Telegraph;
        IsEnraged = _fight.Phase == 2;
        IsDefeated = _fight.IsDefeated;
        double phase = Math.Max(0.001, _fight.CurrentPhase.Countdown.TotalSeconds);
        (CountdownText, CountdownShare) = _fight.Stance switch
        {
            BossStance.Telegraph => ("Attack!", 0),
            BossStance.Defeated => ("Beaten", 0),
            _ => (string.Create(CultureInfo.InvariantCulture, $"{Math.Ceiling(_fight.CountdownLeft.TotalSeconds):0}"), Math.Clamp(_fight.CountdownLeft.TotalSeconds / phase, 0, 1)),
        };
    }

    /// <summary>
    /// Plays a tick's boss moments: a telegraph winds up and holds, an attack plays.
    /// </summary>
    /// <param name="notices">The tick's notices.</param>
    public void Apply(IReadOnlyList<BossNotice> notices)
    {
        ArgumentNullException.ThrowIfNull(notices);
        foreach (BossNotice notice in notices)
        {
            if (notice.Kind == BossNoticeKind.Attack)
            {
                StruckSquares = notice.Squares;
                Strikes = notice.Attacks;
            }

            Play(notice.Kind == BossNoticeKind.Telegraph
                ? new BossAct(BossActKind.Telegraph, Art.Telegraph, SpriteClip.IntroThenLoop(TelegraphHold), 0, 0)
                : new BossAct(BossActKind.Attack, Art.Attack, SpriteClip.Once, 0, 0));
        }

        Update();
    }

    /// <summary>
    /// Plays what a word did: the hurt (from frame 2 when a hurt still plays), then the enraged transition when it took
    /// the boss into phase 2, or the defeat when it beat it.
    /// </summary>
    /// <param name="hit">The word's hit.</param>
    public void Hit(BossHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (hit.Defeated)
        {
            Play(new BossAct(BossActKind.Defeat, Art.Defeat, SpriteClip.Once, 0, 0));
        }
        else if (hit.EnteredPhaseTwo)
        {
            Play(new BossAct(BossActKind.Enrage, Art.Enraged, SpriteClip.IntroThenLoop(EnragedLoop), 0, 0));
        }
        else if (Act.Kind is not (BossActKind.Telegraph or BossActKind.Attack))
        {
            int start = Act.Kind == BossActKind.Hurt ? BossArt.HurtRestartFrame - 1 : 0;
            Play(new BossAct(BossActKind.Hurt, Art.Hurt, SpriteClip.Once, 0, start));
        }

        Update();
    }

    /// <summary>
    /// Takes back what the view played to its end: a one-shot gives way to the idle (the enraged loop in phase 2); the
    /// defeat stays on its empty last frame.
    /// </summary>
    /// <param name="act">The act that ended.</param>
    public void Finished(BossAct act)
    {
        if (act != Act || act.Kind is BossActKind.Defeat or BossActKind.Idle or BossActKind.Telegraph or BossActKind.Enrage)
        {
            return;
        }

        Play(Idle());
    }

    /// <summary>
    /// Tells the game an attack's impact frame came.
    /// </summary>
    /// <param name="act">The attack.</param>
    public void Struck(BossAct act)
    {
        if (act == Act && act.Kind == BossActKind.Attack)
        {
            Impact?.Invoke(this, EventArgs.Empty);
        }
    }

    private BossAct Idle() => IsEnraged
        ? new BossAct(BossActKind.Idle, Art.Enraged, new SpriteClip { Mode = SpriteClipMode.Loop, Segment = EnragedLoop }, 0, 0)
        : new BossAct(BossActKind.Idle, Art.Idle, SpriteClip.Loop, 0, 0);

    private void Play(BossAct act) => Act = act with { Number = ++_acts };
}
