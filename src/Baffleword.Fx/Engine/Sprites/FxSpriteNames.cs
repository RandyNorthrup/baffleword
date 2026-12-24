// <copyright file="FxSpriteNames.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The names of the sprite sheets the game ships (each a folder of the sprite library).
/// </summary>
public static class FxSpriteNames
{
    /// <summary>A Gold tile's skin: a molten-gold sheen drawn under its letter.</summary>
    public const string GoldShimmer = "gold_shimmer";

    /// <summary>A used Gold tile's burst of star coins.</summary>
    public const string GoldBurst = "gold_burst";

    /// <summary>A wildcard tile's turning galaxy swirl.</summary>
    public const string WildcardSwirl = "wildcard_swirl_loop";

    /// <summary>A used wildcard's reveal: the swirl collapses into stardust and the letter it became shows.</summary>
    public const string WildcardReveal = "wildcard_reveal";

    /// <summary>A spinning coin: the HUD's coin and the coins in flight.</summary>
    public const string CoinSpin = "coin_spin_loop";

    /// <summary>A coin collected: it pops off its tile and is released to fly as its release frame ends.</summary>
    public const string CoinCollect = "coin_collect";
}
