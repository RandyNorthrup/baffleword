// <copyright file="TileTuningEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The catalog's <c>tuning.tiles</c> section, as written.
/// </summary>
internal sealed record TileTuningEntry
{
    /// <summary>Gets the seconds a Clock tile adds.</summary>
    public double ClockSeconds { get; init; }

    /// <summary>Gets the coins a Coin tile adds.</summary>
    public int CoinTileCoins { get; init; }

    /// <summary>Gets the coins a Gem gives when the bank is full.</summary>
    public int GemFullBankCoins { get; init; }

    /// <summary>Gets the most layers ice can have.</summary>
    public int MaximumIceLayers { get; init; }

    /// <summary>Gets the seconds between vine spreads.</summary>
    public double VineSpreadSeconds { get; init; }

    /// <summary>Gets the share of the board vines may cover by spreading.</summary>
    public double VineMaximumShare { get; init; }

    /// <summary>Gets the share of the board vines must cover when a level clears for Jungle Escape.</summary>
    public double OvergrownClearShare { get; init; }

    /// <summary>Gets the frozen tiles one word must free for an avalanche.</summary>
    public int AvalancheTiles { get; init; }

    /// <summary>Gets how long a bomb's fuse burns before it explodes (seconds).</summary>
    public double BombFuseSeconds { get; init; }

    /// <summary>Gets the last part of a bomb's fuse, which burns visibly faster (seconds).</summary>
    public double BombFastSeconds { get; init; }

    /// <summary>Gets how many times as fast the fuse's sheet plays in that last part.</summary>
    public double BombFastRate { get; init; }

    /// <summary>Gets the points a bomb defused by a word adds.</summary>
    public int BombDefusePoints { get; init; }

    /// <summary>Gets the time an exploding bomb takes off the clock (seconds).</summary>
    public double BombPenaltySeconds { get; init; }

    /// <summary>Gets how long after a blast a bomb in it goes off (seconds).</summary>
    public double BombChainSeconds { get; init; }

    /// <summary>Gets the fuse left under which a defused bomb is a close call (seconds).</summary>
    public double BombCloseCallSeconds { get; init; }

    /// <summary>Gets the explosions one chain must reach for a chain reaction.</summary>
    public int ChainReactionBombs { get; init; }

    /// <summary>Gets the explosions a run must survive for Nine Lives.</summary>
    public int ExplosionRunBombs { get; init; }

    /// <summary>Gets how often lava sets a plain neighbor burning (seconds).</summary>
    public double LavaBurnSeconds { get; init; }

    /// <summary>Gets how long a tile burns before it turns to Ash (seconds).</summary>
    public double BurnSeconds { get; init; }

    /// <summary>Gets the Ash tiles the board must hold when a level clears for Lava Hopper.</summary>
    public int AshClearTiles { get; init; }

    /// <summary>Gets how long a lightning tile stays charged (seconds).</summary>
    public double LightningChargeSeconds { get; init; }

    /// <summary>Gets the points each tile a lightning chain bursts adds.</summary>
    public int LightningChainPoints { get; init; }

    /// <summary>Gets the tiles a lightning chain must reach for Storm Chaser.</summary>
    public int LongChainTiles { get; init; }

    /// <summary>Gets how long a discharge stuns a lightning tile's neighbors (seconds).</summary>
    public double StunSeconds { get; init; }

    /// <summary>Gets the time a Pearl adds when a word uses it (seconds).</summary>
    public double PearlSeconds { get; init; }

    /// <summary>Gets the letters a valid word needs to drain a row of the flood.</summary>
    public int DrainWordLength { get; init; }

    /// <summary>Gets how long a tile a wind gust turned counts as freshly flipped (seconds).</summary>
    public double FreshFlipSeconds { get; init; }

    /// <summary>Gets the freshly flipped tiles a word must use for Gone with the Wind.</summary>
    public int FlippedTileWordTiles { get; init; }

    /// <summary>Gets how often a Spinner's letter turns (seconds).</summary>
    public double SpinnerSeconds { get; init; }

    /// <summary>Gets how long a Fading tile's letter shows before it fades (seconds).</summary>
    public double FadeSeconds { get; init; }
}
