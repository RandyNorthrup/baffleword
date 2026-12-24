// <copyright file="MusicTrack.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Named music tracks. Each maps to a file and loop points in the music table.
/// </summary>
public enum MusicTrack
{
    /// <summary>Main menu loop.</summary>
    Menu,

    /// <summary>First calm loop for Tournament and Casual play.</summary>
    Focus1,

    /// <summary>Second calm loop for Tournament and Casual play.</summary>
    Focus2,

    /// <summary>Third calm loop for Tournament and Casual play.</summary>
    Focus3,

    /// <summary>Jingle for the results screen after a round (plays once).</summary>
    ResultsClear,

    /// <summary>Fanfare stinger for a new high score (plays once).</summary>
    NewHighScore,

    /// <summary>Mole King Mayhem boss loop.</summary>
    BossMoleKing,

    /// <summary>Mole King Mayhem enraged loop.</summary>
    BossMoleKingPhase2,

    /// <summary>Frozen Dominion boss loop.</summary>
    BossIceDragon,

    /// <summary>Frozen Dominion enraged loop.</summary>
    BossIceDragonPhase2,

    /// <summary>Ember Tyrant boss loop.</summary>
    BossFireDragon,

    /// <summary>Ember Tyrant enraged loop.</summary>
    BossFireDragonPhase2,

    /// <summary>Thunderbird Wrath boss loop.</summary>
    BossThunderbird,

    /// <summary>Thunderbird Wrath enraged loop.</summary>
    BossThunderbirdPhase2,

    /// <summary>Sphinx battle music.</summary>
    BossSphinx,

    /// <summary>Sphinx enraged music.</summary>
    BossSphinxPhase2,

    /// <summary>Gearmaster battle music.</summary>
    BossSteampunkRobot,

    /// <summary>Gearmaster enraged music.</summary>
    BossSteampunkRobotPhase2,

    /// <summary>Wizard battle music.</summary>
    BossWizard,

    /// <summary>Wizard enraged music.</summary>
    BossWizardPhase2,

    /// <summary>Alien UFO battle music.</summary>
    BossAlienUfo,

    /// <summary>Alien UFO enraged music.</summary>
    BossAlienUfoPhase2,

    /// <summary>Glitch Virus battle music.</summary>
    BossGlitchVirus,

    /// <summary>Glitch Virus enraged music.</summary>
    BossGlitchVirusPhase2,

    /// <summary>Black Panther battle music.</summary>
    BossBlackPanther,

    /// <summary>Black Panther enraged music.</summary>
    BossBlackPantherPhase2,

    /// <summary>Giant Octopus battle music.</summary>
    BossGiantOctopus,

    /// <summary>Giant Octopus enraged music.</summary>
    BossGiantOctopusPhase2,

    /// <summary>Jester in the Box battle music.</summary>
    BossJesterInTheBox,

    /// <summary>Jester in the Box enraged music.</summary>
    BossJesterInTheBoxPhase2,
}
