// <copyright file="AchievementFeature.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// The game feature an achievement or progress counter needs. Achievements for a feature that has not
/// shipped can't unlock and are hidden from the Achievements screen (see <see cref="IFeatureAvailability"/>).
/// </summary>
public enum AchievementFeature
{
    /// <summary>
    /// Classic play on the Standard, Big and Super boards. Its lifetime achievements count every play style; its
    /// per-round feats count Tournament rounds only.
    /// </summary>
    Tournament,

    /// <summary>
    /// Casual play: no timer, unranked, hints.
    /// </summary>
    Casual,

    /// <summary>
    /// Custom games with player-chosen board, timer and minimum length.
    /// </summary>
    Custom,

    /// <summary>
    /// Board rotation during a round, in every play style.
    /// </summary>
    Rotate,

    /// <summary>
    /// The date-seeded Daily board and its streaks.
    /// </summary>
    Daily,

    /// <summary>
    /// Shareable seeded boards (board codes).
    /// </summary>
    Seeded,

    /// <summary>
    /// The Numbers variant: letters shown as A = 1 to Z = 26.
    /// </summary>
    Numbers,

    /// <summary>
    /// The Cipher variant: letters shown as symbols, revealed as words are found.
    /// </summary>
    Cipher,

    /// <summary>
    /// The arcade level run with its worlds, mechanics, creatures, spells and shop (M6 and later).
    /// </summary>
    Arcade,

    /// <summary>
    /// The arcade Endless mode.
    /// </summary>
    Endless,

    /// <summary>
    /// The arcade Boss Rush mode (M9+).
    /// </summary>
    BossRush,

    /// <summary>
    /// The arcade Weekly Gauntlet (M9+).
    /// </summary>
    WeeklyGauntlet,

    /// <summary>
    /// The Tileopedia collection book (M9+).
    /// </summary>
    Tileopedia,

    /// <summary>
    /// Earned cosmetics (M9+).
    /// </summary>
    Cosmetics,

    /// <summary>Additional playable levels beyond the first four worlds.</summary>
    ExtendedLevelRun,

    /// <summary>Playable Shifting Sands levels.</summary>
    ShiftingSands,

    /// <summary>Playable Clockwork Foundry levels.</summary>
    ClockworkFoundry,

    /// <summary>Playable Arcane Library levels.</summary>
    ArcaneLibrary,

    /// <summary>Playable Starfall Void levels.</summary>
    StarfallVoid,

    /// <summary>Playable Emerald Jungle levels.</summary>
    EmeraldJungle,

    /// <summary>Playable Neon Arcade levels.</summary>
    NeonArcade,

    /// <summary>Playable Undersea / Atlantis levels.</summary>
    Atlantis,

    /// <summary>Playable Amusement Park levels.</summary>
    AmusementPark,

    /// <summary>Creature encounters outside boss fights.</summary>
    Creatures,

    /// <summary>Spell words and counters.</summary>
    Spells,

    /// <summary>Glitch tiles.</summary>
    GlitchTiles,

    /// <summary>Retro TV tiles.</summary>
    RetroTv,

    /// <summary>Golden Words.</summary>
    GoldenWords,

    /// <summary>Boards with lightable tiles.</summary>
    LightTheBoard,

    /// <summary>The full set of weather events.</summary>
    FullWeatherCatalog,

    /// <summary>Locally played math puzzles and Daily Math.</summary>
    Math,
}
