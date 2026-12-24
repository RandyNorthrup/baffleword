// <copyright file="TileTuning.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The numbers the bonus and hazard tiles play by, from the catalog's <c>tuning.tiles</c> section, so every one is
/// data: what a Clock, a Coin, a Pearl and a full bank's Gem give, how many layers ice can have, how fast and how far
/// vines spread, how bombs, lava, Ash and lightning behave, how the flood drains and wind-turned tiles count, and the
/// thresholds the tiles' achievements are judged on.
/// </summary>
public sealed record TileTuning
{
    /// <summary>Gets the time a Clock tile adds when a word uses it.</summary>
    public required TimeSpan ClockTime { get; init; }

    /// <summary>Gets the coins a Coin tile adds when a word uses it.</summary>
    public required int CoinTileCoins { get; init; }

    /// <summary>Gets the coins a Gem gives instead when every consumable stack in the bank is full.</summary>
    public required int GemFullBankCoins { get; init; }

    /// <summary>Gets the most layers a frozen tile can have.</summary>
    public required int MaximumIceLayers { get; init; }

    /// <summary>Gets how often an overgrown tile spreads to a plain neighbor.</summary>
    public required TimeSpan VineSpreadInterval { get; init; }

    /// <summary>Gets the share of the board vines may cover by spreading, above 0 and at most 1.</summary>
    public required double VineMaximumShare { get; init; }

    /// <summary>Gets the share of the board vines must cover when a level clears for Jungle Escape.</summary>
    public required double OvergrownClearShare { get; init; }

    /// <summary>Gets the frozen tiles one word must free for an avalanche.</summary>
    public required int AvalancheTiles { get; init; }

    /// <summary>Gets how long a bomb's fuse burns before it explodes.</summary>
    public required TimeSpan BombFuse { get; init; }

    /// <summary>Gets the last part of a bomb's fuse, which burns visibly faster.</summary>
    public required TimeSpan BombFastFuse { get; init; }

    /// <summary>
    /// Gets how many times as fast the fuse's sheet plays in its last part (<see cref="BombFastFuse"/>), 1 to 4; the
    /// fuse itself stays <see cref="BombFuse"/> of play.
    /// </summary>
    public required double BombFastRate { get; init; }

    /// <summary>Gets the points a bomb defused by a word adds.</summary>
    public required int BombDefusePoints { get; init; }

    /// <summary>Gets the time an exploding bomb takes off the clock.</summary>
    public required TimeSpan BombPenalty { get; init; }

    /// <summary>Gets how long after a blast a bomb in it goes off.</summary>
    public required TimeSpan BombChainDelay { get; init; }

    /// <summary>Gets the fuse left under which a defused bomb is a close call.</summary>
    public required TimeSpan BombCloseCall { get; init; }

    /// <summary>Gets the explosions one chain must reach for a chain reaction.</summary>
    public required int ChainReactionBombs { get; init; }

    /// <summary>Gets the explosions a run must survive for Nine Lives.</summary>
    public required int ExplosionRunBombs { get; init; }

    /// <summary>Gets how often lava sets a plain neighbor burning.</summary>
    public required TimeSpan LavaBurnInterval { get; init; }

    /// <summary>Gets how long a tile burns before it turns to Ash.</summary>
    public required TimeSpan BurnTime { get; init; }

    /// <summary>Gets the Ash tiles the board must hold when a level clears for Lava Hopper.</summary>
    public required int AshClearTiles { get; init; }

    /// <summary>Gets how long a lightning tile stays charged.</summary>
    public required TimeSpan LightningCharge { get; init; }

    /// <summary>Gets the points each tile a lightning chain bursts adds.</summary>
    public required int LightningChainPoints { get; init; }

    /// <summary>Gets the tiles a lightning chain must reach for Storm Chaser.</summary>
    public required int LongChainTiles { get; init; }

    /// <summary>Gets how long a discharge stuns a lightning tile's neighbors.</summary>
    public required TimeSpan StunTime { get; init; }

    /// <summary>Gets the time a Pearl adds when a word uses it.</summary>
    public required TimeSpan PearlTime { get; init; }

    /// <summary>Gets the letters a valid word needs to drain a row of the flood.</summary>
    public required int DrainWordLength { get; init; }

    /// <summary>Gets how long a tile a wind gust turned counts as freshly flipped.</summary>
    public required TimeSpan FreshFlipTime { get; init; }

    /// <summary>Gets the freshly flipped tiles a word must use for Gone with the Wind.</summary>
    public required int FlippedTileWordTiles { get; init; }

    /// <summary>Gets how often a Spinner's letter turns to the next face of its die.</summary>
    public required TimeSpan SpinnerInterval { get; init; }

    /// <summary>Gets how long a Fading tile's letter shows before it fades to "?".</summary>
    public required TimeSpan FadeTime { get; init; }
}
