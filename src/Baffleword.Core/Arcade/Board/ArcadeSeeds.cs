// <copyright file="ArcadeSeeds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// Where every random draw of the Arcade comes from. A run (or an Endless session) has one <see cref="BoardSeed"/>;
/// each level's seed is derived from it, and each session draws from PCG32 streams of its own (ASCII names, like the
/// Cipher key's), so the deal, the cascades and the modifier spawns never share a sequence and the same seed with the
/// same moves always plays the same way.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><see cref="LevelStream"/> ("ARCLEVEL"): level <c>n</c>'s seed is the <c>n</c>-th pair of draws
/// on it from the run seed, high word first.</description></item>
/// <item><description>The opening deal is the classic board of the session seed
/// (<see cref="Services.BoardGenerator"/>'s draws); when it holds too few words, the next seeds come from
/// <see cref="DealStream"/> ("ARCDEALS").</description></item>
/// <item><description><see cref="RerollStream"/> ("ARCROLLS"): the cascades' and Shake's shuffles and rolls, in the
/// order they happen.</description></item>
/// <item><description><see cref="SpawnStream"/> ("ARCSPAWN"): one draw per new tile and spawn-table entry, whether or
/// not the modifier appears; modifiers' own draws (<see cref="ModifierContext.Random"/>) come after on the same
/// stream.</description></item>
/// <item><description><see cref="ShopStream"/> ("ARCSHOPS"): the shop before a level, on that level's
/// seed.</description></item>
/// </list>
/// </remarks>
public static class ArcadeSeeds
{
    /// <summary>The stream level seeds are drawn on: "ARCLEVEL" in ASCII.</summary>
    public const ulong LevelStream = 0x4152_434C_4556_454CUL;

    /// <summary>The stream replacement deals are drawn on: "ARCDEALS" in ASCII.</summary>
    public const ulong DealStream = 0x4152_4344_4541_4C53UL;

    /// <summary>The stream cascades shuffle and roll on: "ARCROLLS" in ASCII.</summary>
    public const ulong RerollStream = 0x4152_4352_4F4C_4C53UL;

    /// <summary>The stream modifier spawns are drawn on: "ARCSPAWN" in ASCII.</summary>
    public const ulong SpawnStream = 0x4152_4353_5041_574EUL;

    /// <summary>The stream the shop between levels draws its stock and deal from, on the level's seed ("ARCSHOPS").</summary>
    public const ulong ShopStream = 0x4152_4353_484F_5053UL;

    /// <summary>
    /// The stream tile modifiers draw on as they play: a vine's spread, a Gem's consumable ("ARCSPRED"), apart from the
    /// spawn stream so their draws never shift what spawns.
    /// </summary>
    public const ulong SpreadStream = 0x4152_4353_5052_4544UL;

    /// <summary>
    /// The stream the weather draws on: where a Blizzard's frost, an Eruption's lava bombs and a Thunderstorm's strikes
    /// land, how many strikes there are, a Wind Gust's line and turns ("ARCWTHER").
    /// </summary>
    public const ulong WeatherStream = 0x4152_4357_5448_4552UL;

    /// <summary>
    /// The stream a boss fight draws on: where its attacks land (the letters stolen, the column frozen, the rows and
    /// columns burned, the tiles struck, the gust's line and turns) ("ARCBOSSS").
    /// </summary>
    public const ulong BossStream = 0x4152_4342_4F53_5353UL;

    /// <summary>The independent stream for visitor timing, targets and loot.</summary>
    public const ulong VisitorStream = 0x5649_5349_544F_5253UL;

    private const int WordBits = 32;

    /// <summary>
    /// Gets the seed of a level of a run.
    /// </summary>
    /// <param name="runSeed">The run's seed.</param>
    /// <param name="level">The level's number, from 1.</param>
    /// <returns>The level's seed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is below 1.</exception>
    public static BoardSeed LevelSeed(BoardSeed runSeed, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        SeededRandomSource stream = SeededRandomSource.FromSeedAndStream(runSeed.Value, LevelStream);
        BoardSeed seed = default;
        for (int i = 0; i < level; i++)
        {
            seed = NextSeed(stream);
        }

        return seed;
    }

    /// <summary>
    /// Draws a 64-bit seed from a stream: two draws, the first the high word.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The seed.</returns>
    public static BoardSeed NextSeed(IRandomSource stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ulong high = stream.NextUInt32();
        ulong low = stream.NextUInt32();
        return new BoardSeed((high << WordBits) | low);
    }

    /// <summary>
    /// Opens one of a session's streams.
    /// </summary>
    /// <param name="sessionSeed">The session's seed.</param>
    /// <param name="stream">The stream: <see cref="DealStream"/>, <see cref="RerollStream"/> or <see cref="SpawnStream"/>.</param>
    /// <returns>A source positioned at the stream's start.</returns>
    public static SeededRandomSource Open(BoardSeed sessionSeed, ulong stream) => SeededRandomSource.FromSeedAndStream(sessionSeed.Value, stream);
}
