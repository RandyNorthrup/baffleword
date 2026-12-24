// <copyright file="FxPresetIds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Identifiers of the built-in classic presets.
/// </summary>
public static class FxPresetIds
{
    /// <summary>The tile-select pop.</summary>
    public const string TileSelect = "classic.tile-select";

    /// <summary>The selection-path glow trail.</summary>
    public const string PathTrail = "classic.path-trail";

    /// <summary>The valid-word burst: sparkle plus confetti scaled by word length.</summary>
    public const string WordBurst = "classic.word-burst";

    /// <summary>The invalid-word shake.</summary>
    public const string InvalidShake = "classic.invalid-shake";

    /// <summary>The floating score label with overshoot.</summary>
    public const string ScoreFloat = "classic.score-float";

    /// <summary>The achievement sparkle.</summary>
    public const string AchievementSparkle = "classic.achievement-sparkle";

    /// <summary>The hint glow pulse on a tile.</summary>
    public const string HintPulse = "classic.hint-pulse";

    /// <summary>The hint ghost trail along a word's path.</summary>
    public const string HintTrail = "classic.hint-trail";

    /// <summary>The Cipher reveal: a ring and sparkles on each tile whose letter a found word revealed.</summary>
    public const string CipherReveal = "classic.cipher-reveal";

    /// <summary>The arcade's coin sparkle, where coins leave a tile and where they land.</summary>
    public const string CoinSparkle = "arcade.coin-sparkle";

    /// <summary>A bomb's blast: sparks, a shockwave ring, shake and hit-stop (its flash and smoke are in its sheet).</summary>
    public const string BombBlast = "arcade.bomb-blast";

    /// <summary>A boss's attack landing: a 60 ms hit-stop and a shake.</summary>
    public const string BossImpact = "arcade.boss-impact";

    /// <summary>The leaves a cut vine scatters, drawn from the arcade's leaf sheet.</summary>
    public const string VineLeaves = "arcade.vine-leaves";

    /// <summary>The leaves a wind gust blows off a tile as it turns it, drawn from the arcade's leaf sheet.</summary>
    public const string GustLeaves = "arcade.gust-leaves";

    /// <summary>Slow-mo's time ripple: slow, desaturated rings spreading from the clock.</summary>
    public const string TimeRipple = "arcade.time-ripple";

    /// <summary>Clock Freeze's frost: ice shards and a cold ring bursting over the clock as its crust forms.</summary>
    public const string FrostCrust = "arcade.frost-crust";

    /// <summary>+15 s's clock burst: gold sparks thrown from the clock.</summary>
    public const string ClockBurst = "arcade.clock-burst";

    /// <summary>Shake's dice tumble: small dice-white chips tumbling off each rolled tile.</summary>
    public const string DiceTumble = "arcade.dice-tumble";

    /// <summary>Swap's spark arc: sparks thrown up from each of the two tiles as they trade places.</summary>
    public const string SwapSparks = "arcade.swap-sparks";

    /// <summary>A Fading tile's wisps: pale wisps rising off it as its letter fades.</summary>
    public const string FadeWisps = "arcade.fade-wisps";
}
