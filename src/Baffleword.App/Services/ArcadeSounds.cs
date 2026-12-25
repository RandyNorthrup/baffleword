// <copyright file="ArcadeSounds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Fx;

/// <summary>Plays Arcade audio from resolved game events and owns the loops audible during one level.</summary>
/// <param name="player">Plays the sounds.</param>
internal sealed class ArcadeSounds(ISoundEffectPlayer player)
{
    private static readonly TimeSpan _loopFade = TimeSpan.FromMilliseconds(150);
    private static readonly SoundEffect[] _loops =
    [
        SoundEffect.BombFuseLoop, SoundEffect.LavaLoop, SoundEffect.BurningLoop, SoundEffect.LightningChargedLoop,
        SoundEffect.WaterLoop, SoundEffect.GoldenHourLoop, SoundEffect.BlizzardLoop, SoundEffect.RainLoop, SoundEffect.ThunderbirdHoverLoop,
    ];

    private readonly Dictionary<SoundEffect, ISoundHandle?> _playing = [];
    private readonly HashSet<SoundEffect> _wanted = [];
    private readonly PriorityQueue<SoundEffect, TimeSpan> _landings = new();
    private int _bossSecond;
    private bool _shortFuse;

    /// <summary>Stops board ambience while the clock is held or the screen is left.</summary>
    public void Stop()
    {
        foreach (ISoundHandle? handle in _playing.Values)
        {
            handle?.StopPlayback(_loopFade);
        }

        _playing.Clear();
        _landings.Clear();
    }

    /// <summary>Schedules pickup sounds on the same clock as the coin flights.</summary>
    /// <param name="release">Time at the collect sheet's release marker.</param>
    /// <param name="coins">Coins collected.</param>
    /// <param name="still">Whether reduced motion skips the flight.</param>
    public void FlyCoins(TimeSpan release, int coins, bool still)
    {
        if (still)
        {
            player.Play(SoundEffect.CoinLand);
            return;
        }

        for (int i = 0; i < Math.Min(coins, CoinsFlownCommand.MaximumFlights); i++)
        {
            TimeSpan due = release + TimeSpan.FromSeconds(CoinsFlownCommand.FlightSeconds + (i * CoinsFlownCommand.LaunchStagger));
            _landings.Enqueue(SoundEffect.CoinLand, due);
        }
    }

    /// <summary>Sounds an Eruption projectile during its flight and on its landing.</summary>
    /// <param name="now">Play time at launch.</param>
    /// <param name="flight">Visible flight time.</param>
    public void LavaBomb(TimeSpan now, TimeSpan flight)
    {
        if (flight <= TimeSpan.Zero)
        {
            player.Play(SoundEffect.LavaBombImpact);
            return;
        }

        player.Play(SoundEffect.LavaBombFall);
        _landings.Enqueue(SoundEffect.LavaBombImpact, now + flight);
    }

    /// <summary>Sounds scheduled coin and projectile landings.</summary>
    /// <param name="now">Elapsed play time.</param>
    public void PlayDue(TimeSpan now)
    {
        while (_landings.TryPeek(out SoundEffect cue, out TimeSpan due) && due <= now)
        {
            _landings.Dequeue();
            player.Play(cue);
        }
    }

    /// <summary>Starts a new level's warning timers.</summary>
    public void Reset()
    {
        Stop();
        _bossSecond = 0;
        _shortFuse = false;
    }

    /// <summary>Updates ambience and imminent attack and fuse warnings.</summary>
    /// <param name="session">The current, running level.</param>
    public void Update(ArcadeSession session)
    {
        _wanted.Clear();
        bool shortFuse = false;
        foreach (ArcadeTile tile in session.Board.Tiles)
        {
            switch (tile.Modifier?.Id)
            {
                case BombModifier.ModifierId:
                    _wanted.Add(SoundEffect.BombFuseLoop);
                    shortFuse |= BombModifier.IsFuseShort(tile.ModifierState, session.Rules.Tuning.Tiles);
                    break;
                case LavaModifier.ModifierId:
                    _wanted.Add(SoundEffect.LavaLoop);
                    break;
                case BurningModifier.ModifierId or FlamingModifier.ModifierId:
                    _wanted.Add(SoundEffect.BurningLoop);
                    break;
                case LightningModifier.ModifierId:
                    _wanted.Add(SoundEffect.LightningChargedLoop);
                    break;
                default:
                    break;
            }
        }

        if (shortFuse && !_shortFuse)
        {
            player.Play(SoundEffect.BombFuseWarning);
        }

        _shortFuse = shortFuse;
        foreach (WeatherKind kind in session.ActiveWeather)
        {
            switch (kind)
            {
                case WeatherKind.Blizzard:
                    _wanted.Add(SoundEffect.BlizzardLoop);
                    break;
                case WeatherKind.GoldenHour:
                    _wanted.Add(SoundEffect.GoldenHourLoop);
                    break;
                case WeatherKind.Flood or WeatherKind.Thunderstorm:
                    _wanted.Add(SoundEffect.RainLoop);
                    break;
                default:
                    break;
            }
        }

        if (session.Board.WaterRows > 0)
        {
            _wanted.Add(SoundEffect.WaterLoop);
        }

        if (session.Boss is { } boss)
        {
            if (boss.Boss.Id == "thunderbird")
            {
                _wanted.Add(SoundEffect.ThunderbirdHoverLoop);
            }

            int second = (int)Math.Ceiling(boss.CountdownLeft.TotalSeconds);
            if (boss.Stance == BossStance.Countdown && second is >= 1 and <= 3 && second != _bossSecond)
            {
                player.Play(SoundEffect.BossCountdownTick);
            }

            _bossSecond = second;
        }

        foreach (SoundEffect loop in _loops)
        {
            if (_wanted.Contains(loop))
            {
                // Also when the mixer gave the loop's voice to a louder moment, or sounds were off when it began.
                if (!_playing.TryGetValue(loop, out ISoundHandle? current) || current is not { IsPlaying: true })
                {
                    _playing[loop] = player.PlayLoop(loop);
                }
            }
            else if (_playing.Remove(loop, out ISoundHandle? handle))
            {
                handle?.StopPlayback(_loopFade);
            }
        }
    }

    /// <summary>Plays pickups and boss damage from an accepted word.</summary>
    /// <param name="word">The resolved word.</param>
    /// <param name="bossId">The current boss, if any.</param>
    public void Word(ArcadeWordResult word, string? bossId)
    {
        foreach (UsedModifier tile in word.UsedModifiers)
        {
            Play(tile.ModifierId switch
            {
                ClockModifier.ModifierId => SoundEffect.ClockTile,
                CoinModifier.ModifierId => SoundEffect.CoinTile,
                GemModifier.ModifierId => SoundEffect.GemShatter,
                PearlModifier.ModifierId => SoundEffect.PearlUse,
                FireOpalModifier.ModifierId => SoundEffect.OpalUse,
                _ => null,
            });
        }

        if (word.Boss is not { } hit || BossCues.For(bossId) is not { } boss)
        {
            return;
        }

        player.Play(SoundEffect.BossDamage);
        player.Play(hit switch
        {
            { Defeated: true } => boss.Defeat,
            { EnteredPhaseTwo: true } => boss.Enraged,
            _ => boss.Hurt,
        });
        if (hit.Defeated || hit.EnteredPhaseTwo)
        {
            player.Play(hit.Defeated ? SoundEffect.BossDefeated : SoundEffect.BossPhaseTwo);
        }

        if (hit.Bonks > 0)
        {
            player.Play(SoundEffect.MoleKingBonk);
            player.Play(SoundEffect.LetterReturn);
        }

        if (hit.Interrupted)
        {
            player.Play(bossId == "black-panther" ? SoundEffect.BlackPantherHurt : SoundEffect.FireDragonInterrupted);
        }
    }

    /// <summary>Plays attack sounds at the sprite's impact.</summary>
    /// <param name="bossId">The current boss.</param>
    /// <param name="attacks">The attacks on this beat.</param>
    /// <param name="anchored">Whether an Anchor held the board still.</param>
    public void BossImpact(string bossId, IReadOnlyList<BossAttack> attacks, bool anchored)
    {
        Play(BossCues.For(bossId)?.Impact);
        foreach (BossAttack attack in attacks)
        {
            Play(attack.Kind switch
            {
                BossAttackKind.StealLetters => SoundEffect.MoleKingSteal,
                BossAttackKind.FreezeColumn => SoundEffect.IceDragonBreath,
                BossAttackKind.Burn => SoundEffect.FireDragonBreath,
                BossAttackKind.Strike => SoundEffect.ThunderStrike,
                BossAttackKind.Gust => anchored ? SoundEffect.AnchorHold : SoundEffect.ThunderbirdGust,
                _ => null,
            });
        }
    }

    /// <summary>Plays the arrival of the level's boss.</summary>
    /// <param name="bossId">The level's boss, if any.</param>
    public void BossArrival(string? bossId) => Play(BossCues.For(bossId)?.Intro);

    /// <summary>Plays the weather announcements and boss attacks reported by the clock.</summary>
    /// <param name="tick">The tick being presented.</param>
    /// <param name="session">The current game state.</param>
    public void Tick(ArcadeTick tick, ArcadeSession session)
    {
        foreach (WeatherNotice notice in tick.Weather)
        {
            PlayWeather(notice, session.IsAnchored);
        }

        foreach (BossNotice notice in tick.Boss)
        {
            if (notice.Kind == BossNoticeKind.Telegraph)
            {
                Play(BossCues.For(session.Boss?.Boss.Id)?.Telegraph);
            }
        }
    }

    /// <summary>Plays only board changes that actually happened.</summary>
    /// <param name="changes">The effects produced by a tick or word.</param>
    /// <param name="tiles">Current level tuning.</param>
    public void Effects(IReadOnlyList<AppliedModifierEffect> changes, TileTuning tiles)
    {
        int freed = 0;
        foreach (AppliedModifierEffect change in changes)
        {
            if (!change.Applied)
            {
                continue;
            }

            Play(change.Effect switch
            {
                BombDefusedEffect => SoundEffect.BombDefuse,
                BombExplodedEffect bomb => bomb.ChainPosition == tiles.ChainReactionBombs ? SoundEffect.BombChain : SoundEffect.BombExplode,
                LightningChainEffect => SoundEffect.LightningChain,
                LightningDischargedEffect => SoundEffect.LightningDischarge,
                ConsumableChargedEffect => SoundEffect.GemCharge,
                ChainBrokenEffect => SoundEffect.ChainBreak,
                TileFadedEffect => SoundEffect.FadeOut,
                BoardTurnEffect => SoundEffect.BoardTurn,
                WaterChangedEffect water => water.RowsAfter > water.RowsBefore ? SoundEffect.FloodRise : SoundEffect.FloodDrain,
                ChangeFaceEffect when change.ModifierId == SpinnerModifier.ModifierId => SoundEffect.SpinnerFlip,
                ChangeFaceEffect when change.ModifierId == WeatherKinds.SourceOf(WeatherKind.WindGust) => SoundEffect.TileFlip,
                SetModifierStateEffect when change.ModifierId == LockedModifier.ModifierId => SoundEffect.ChainRattle,
                SetModifierStateEffect when change.ModifierId == FrozenModifier.ModifierId && change.Trigger == ModifierTrigger.NeighborUsed => SoundEffect.IceCrack,
                PlaceModifierEffect { ModifierId: LavaModifier.ModifierId } when change.ModifierId == WeatherKinds.SourceOf(WeatherKind.Eruption) => null,
                PlaceModifierEffect placed => Placed(placed.ModifierId),
                ClearModifierEffect when change.Trigger == ModifierTrigger.NeighborUsed => change.ModifierId switch
                {
                    FrozenModifier.ModifierId => SoundEffect.IceShatter,
                    VineModifier.ModifierId => SoundEffect.VineCut,
                    AshModifier.ModifierId => SoundEffect.AshCrumble,
                    LavaModifier.ModifierId => SoundEffect.LavaCool,
                    _ => null,
                },
                _ => null,
            });
            if (change.ModifierId == FrozenModifier.ModifierId && change.Trigger == ModifierTrigger.NeighborUsed && change.Effect is ClearModifierEffect)
            {
                freed++;
            }
        }

        if (freed >= tiles.AvalancheTiles)
        {
            player.Play(SoundEffect.IceAvalanche);
        }
    }

    private static SoundEffect? Placed(string id) => id switch
    {
        FrozenModifier.ModifierId => SoundEffect.FrostForm,
        VineModifier.ModifierId => SoundEffect.VineGrow,
        BurningModifier.ModifierId => SoundEffect.LavaIgnite,
        AshModifier.ModifierId => SoundEffect.AshSettle,
        LavaModifier.ModifierId => SoundEffect.LavaIgnite,
        LightningModifier.ModifierId => SoundEffect.ThunderStrike,
        _ => null,
    };

    private void PlayWeather(WeatherNotice notice, bool anchored)
    {
        if (notice.Phase == WeatherPhase.Announced)
        {
            player.Play(notice.Kind == WeatherKind.GoldenHour ? SoundEffect.WeatherWarningGood : SoundEffect.WeatherWarning);
            Play(notice.Kind switch
            {
                WeatherKind.WindGust => SoundEffect.WindGustWarning,
                WeatherKind.BoardTurn => SoundEffect.BoardTurnWarning,
                _ => null,
            });
            return;
        }

        if (notice.Phase == WeatherPhase.Ended)
        {
            player.Play(SoundEffect.WeatherEnd);
            return;
        }

        Play(notice.Kind switch
        {
            WeatherKind.GoldenHour => SoundEffect.GoldenHour,
            WeatherKind.Blizzard => SoundEffect.BlizzardStart,
            WeatherKind.Eruption => SoundEffect.EruptionStart,
            WeatherKind.Thunderstorm => SoundEffect.ThunderRoll,
            WeatherKind.Earthquake => SoundEffect.SkyEarthquake,
            WeatherKind.Tornado => SoundEffect.SkyTornado,
            WeatherKind.Heatwave => SoundEffect.SkyHeatwave,
            WeatherKind.Aurora => SoundEffect.SkyAurora,
            WeatherKind.Rainbow => SoundEffect.SkyRainbow,
            WeatherKind.WindGust => anchored ? SoundEffect.AnchorHold : SoundEffect.WindGust,
            WeatherKind.BoardTurn when anchored => SoundEffect.AnchorHold,
            _ => null,
        });
    }

    private void Play(SoundEffect? cue)
    {
        if (cue is { } effect)
        {
            player.Play(effect);
        }
    }

    private sealed record BossCues(SoundEffect Intro, SoundEffect Telegraph, SoundEffect Hurt, SoundEffect Enraged, SoundEffect Defeat, SoundEffect? Impact = null)
    {
        private static readonly BossCues _mole = new(SoundEffect.MoleKingIntro, SoundEffect.MoleKingTelegraph, SoundEffect.MoleKingHurt, SoundEffect.MoleKingEnraged, SoundEffect.MoleKingDefeat);
        private static readonly BossCues _ice = new(SoundEffect.IceDragonIntro, SoundEffect.IceDragonTelegraph, SoundEffect.IceDragonHurt, SoundEffect.IceDragonEnraged, SoundEffect.IceDragonDefeat);
        private static readonly BossCues _fire = new(SoundEffect.FireDragonArrival, SoundEffect.FireDragonInhale, SoundEffect.FireDragonHurt, SoundEffect.FireDragonEnraged, SoundEffect.FireDragonFlee);
        private static readonly BossCues _thunder = new(SoundEffect.ThunderbirdIntro, SoundEffect.ThunderbirdTelegraph, SoundEffect.ThunderbirdHurt, SoundEffect.ThunderbirdEnraged, SoundEffect.ThunderbirdDefeat);

        private static readonly BossCues _sphinx = new(SoundEffect.SphinxArrival, SoundEffect.SphinxTell, SoundEffect.SphinxHurt, SoundEffect.SphinxRage, SoundEffect.SphinxDefeat, SoundEffect.SphinxHit);
        private static readonly BossCues _steampunkrobot = new(SoundEffect.SteampunkRobotArrival, SoundEffect.SteampunkRobotTell, SoundEffect.SteampunkRobotHurt, SoundEffect.SteampunkRobotRage, SoundEffect.SteampunkRobotDefeat, SoundEffect.SteampunkRobotHit);
        private static readonly BossCues _wizard = new(SoundEffect.WizardArrival, SoundEffect.WizardTell, SoundEffect.WizardHurt, SoundEffect.WizardRage, SoundEffect.WizardDefeat, SoundEffect.WizardHit);
        private static readonly BossCues _alienufo = new(SoundEffect.AlienUfoArrival, SoundEffect.AlienUfoTell, SoundEffect.AlienUfoHurt, SoundEffect.AlienUfoRage, SoundEffect.AlienUfoDefeat, SoundEffect.AlienUfoHit);
        private static readonly BossCues _glitchvirus = new(SoundEffect.GlitchVirusArrival, SoundEffect.GlitchVirusTell, SoundEffect.GlitchVirusHurt, SoundEffect.GlitchVirusRage, SoundEffect.GlitchVirusDefeat, SoundEffect.GlitchVirusHit);
        private static readonly BossCues _blackpanther = new(SoundEffect.BlackPantherArrival, SoundEffect.BlackPantherTell, SoundEffect.BlackPantherHurt, SoundEffect.BlackPantherRage, SoundEffect.BlackPantherDefeat, SoundEffect.BlackPantherHit);
        private static readonly BossCues _giantoctopus = new(SoundEffect.GiantOctopusArrival, SoundEffect.GiantOctopusTell, SoundEffect.GiantOctopusHurt, SoundEffect.GiantOctopusRage, SoundEffect.GiantOctopusDefeat, SoundEffect.GiantOctopusHit);
        private static readonly BossCues _jesterinthebox = new(SoundEffect.JesterInTheBoxArrival, SoundEffect.JesterInTheBoxTell, SoundEffect.JesterInTheBoxHurt, SoundEffect.JesterInTheBoxRage, SoundEffect.JesterInTheBoxDefeat, SoundEffect.JesterInTheBoxHit);

        public static BossCues? For(string? bossId) => bossId switch
        {
            "sphinx" => _sphinx,
            "steampunk-robot" => _steampunkrobot,
            "wizard" => _wizard,
            "alien-ufo" => _alienufo,
            "glitch-virus" => _glitchvirus,
            "black-panther" => _blackpanther,
            "giant-octopus" => _giantoctopus,
            "jester-in-the-box" => _jesterinthebox,
            "mole-king" => _mole,
            "ice-dragon" => _ice,
            "fire-dragon" => _fire,
            "thunderbird" => _thunder,
            _ => null,
        };
    }
}
