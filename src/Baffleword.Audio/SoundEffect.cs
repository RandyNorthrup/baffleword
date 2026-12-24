// <copyright file="SoundEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Enumeration of all available sound effects.
/// </summary>
/// <remarks>
/// New members are appended so the numeric values of existing members never change.
/// </remarks>
public enum SoundEffect
{
    /// <summary>Soft click when hovering/selecting a tile.</summary>
    TileClick,

    /// <summary>Pleasant chime for valid word.</summary>
    WordValid,

    /// <summary>Soft buzz for invalid word.</summary>
    WordInvalid,

    /// <summary>Subtle tick for last 10 seconds.</summary>
    TimerTick,

    /// <summary>Urgent tone for last 5 seconds.</summary>
    TimerWarning,

    /// <summary>Bright ascending arpeggio.</summary>
    RoundStart,

    /// <summary>Gentle descending tone.</summary>
    RoundEnd,

    /// <summary>Triumphant fanfare.</summary>
    AchievementUnlock,

    /// <summary>Barely audible soft tick on button hover.</summary>
    ButtonHover,

    /// <summary>Crisp click on button press.</summary>
    ButtonClick,

    /// <summary>Soft whoosh down on pause.</summary>
    Pause,

    /// <summary>Soft whoosh up on resume.</summary>
    Resume,

    /// <summary>Short brass fanfare when the new-high-score banner appears.</summary>
    NewHighScore,

    /// <summary>Whoosh as a toast notification slides in.</summary>
    ToastWhoosh,

    /// <summary>Bigger confirmation for a valid word of five or six letters.</summary>
    WordValidLong,

    /// <summary>Celebratory sting for a valid word of seven or more letters.</summary>
    WordValidEpic,

    /// <summary>Bell-tree chime as a hint reveals more of a word; each further tier plays it higher.</summary>
    HintChime,

    /// <summary>Wooden pieces settling as the board turns a quarter turn.</summary>
    BoardTurn,

    /// <summary>Harp flourish as the player finishes an untimed round.</summary>
    FinishSting,

    /// <summary>Marimba tick when every word of one length has been found (Casual).</summary>
    LengthComplete,

    /// <summary>Fanfare when every word on the board has been found (Casual).</summary>
    BoardCleared,

    /// <summary>A warm whoosh that slows, as the Arcade's Slow-mo is used.</summary>
    SlowMoUsed,

    /// <summary>An icy crackle and shimmer, as the Arcade's Clock Freeze is used.</summary>
    ClockFreezeUsed,

    /// <summary>A rising two-note tick-ting, as the Arcade's +15 s is used.</summary>
    AddTimeUsed,

    /// <summary>Wooden tiles rattled in a box, as the Arcade's Shake is used.</summary>
    ShakeUsed,

    /// <summary>A soft ka-ching, as an offer is bought in the Arcade's shop.</summary>
    Purchase,

    /// <summary>A quiet wooden tumble as the Arcade's tiles fall and new ones drop in after a word.</summary>
    Cascade,

    /// <summary>A kind "not quite": two gentle falling notes as an Arcade level's target is missed.</summary>
    LevelFailed,

    /// <summary>A warm "done for today" flourish as a Daily is completed.</summary>
    DailyComplete,

    /// <summary>A tiny pop as a result or a board code is copied to share.</summary>
    ShareConfirm,

    /// <summary>A soft glassy tink as a Cipher letter is revealed; fine to repeat quickly.</summary>
    CipherReveal,

    /// <summary>A lock clicking open with a shimmer as a Cipher is solved.</summary>
    CipherSolved,

    /// <summary>A wall of fire whooshing across, as the Arcade's Torch melts every frozen tile.</summary>
    TorchUsed,

    /// <summary>Rapid snips sweeping across, as the Arcade's Shears cut every vine.</summary>
    ShearsUsed,

    /// <summary>Three crisp wire snips with small sparks, as the Arcade's Defuse disarms every bomb.</summary>
    DefuseUsed,

    /// <summary>A whirlpool draining away, as the Arcade's Pump drains the flood.</summary>
    PumpUsed,

    /// <summary>Heavy iron chains dropping with a solid thud, as the Arcade's Anchor holds the board.</summary>
    AnchorUsed,

    /// <summary>A magical swirl with sparkles, as the Arcade's Wild makes a tile a wildcard.</summary>
    WildUsed,

    /// <summary>Two quick whooshes crossing, as the Arcade's Swap trades two tiles.</summary>
    SwapUsed,

    /// <summary>A hammer smashing a stone tile, as the Arcade's Hammer smashes Ash or ice.</summary>
    HammerUsed,

    /// <summary>A metal rod sliding up and charging with a crackle, as the Arcade's Lightning Rod is set.</summary>
    LightningRodUsed,

    /// <summary>Clock tile cue.</summary>
    ClockTile,

    /// <summary>Coin tile cue.</summary>
    CoinTile,

    /// <summary>Coin land cue.</summary>
    CoinLand,

    /// <summary>Gem shatter cue.</summary>
    GemShatter,

    /// <summary>Gem charge cue.</summary>
    GemCharge,

    /// <summary>Frost form cue.</summary>
    FrostForm,

    /// <summary>Ice crack cue.</summary>
    IceCrack,

    /// <summary>Ice shatter cue.</summary>
    IceShatter,

    /// <summary>Ice avalanche cue.</summary>
    IceAvalanche,

    /// <summary>Ice melt cue.</summary>
    IceMelt,

    /// <summary>Vine grow cue.</summary>
    VineGrow,

    /// <summary>Vine cut cue.</summary>
    VineCut,

    /// <summary>Intro card open cue.</summary>
    IntroCardOpen,

    /// <summary>Intro card close cue.</summary>
    IntroCardClose,

    /// <summary>Bomb fuse loop cue.</summary>
    BombFuseLoop,

    /// <summary>Bomb fuse warning cue.</summary>
    BombFuseWarning,

    /// <summary>Bomb defuse cue.</summary>
    BombDefuse,

    /// <summary>Bomb explode cue.</summary>
    BombExplode,

    /// <summary>Bomb chain cue.</summary>
    BombChain,

    /// <summary>Lava loop cue.</summary>
    LavaLoop,

    /// <summary>Lava ignite cue.</summary>
    LavaIgnite,

    /// <summary>Burning loop cue.</summary>
    BurningLoop,

    /// <summary>Ash settle cue.</summary>
    AshSettle,

    /// <summary>Lava cool cue.</summary>
    LavaCool,

    /// <summary>Ash crumble cue.</summary>
    AshCrumble,

    /// <summary>Opal use cue.</summary>
    OpalUse,

    /// <summary>Pearl use cue.</summary>
    PearlUse,

    /// <summary>Lightning charged loop cue.</summary>
    LightningChargedLoop,

    /// <summary>Lightning chain cue.</summary>
    LightningChain,

    /// <summary>Lightning discharge cue.</summary>
    LightningDischarge,

    /// <summary>Flood rise cue.</summary>
    FloodRise,

    /// <summary>Flood drain cue.</summary>
    FloodDrain,

    /// <summary>Water loop cue.</summary>
    WaterLoop,

    /// <summary>Wind gust warning cue.</summary>
    WindGustWarning,

    /// <summary>Wind gust cue.</summary>
    WindGust,

    /// <summary>Tile flip cue.</summary>
    TileFlip,

    /// <summary>Weather warning cue.</summary>
    WeatherWarning,

    /// <summary>Weather warning good cue.</summary>
    WeatherWarningGood,

    /// <summary>Golden hour cue.</summary>
    GoldenHour,

    /// <summary>Golden hour loop cue.</summary>
    GoldenHourLoop,

    /// <summary>Blizzard start cue.</summary>
    BlizzardStart,

    /// <summary>Blizzard loop cue.</summary>
    BlizzardLoop,

    /// <summary>Eruption start cue.</summary>
    EruptionStart,

    /// <summary>Lava bomb fall cue.</summary>
    LavaBombFall,

    /// <summary>Lava bomb impact cue.</summary>
    LavaBombImpact,

    /// <summary>Thunder roll cue.</summary>
    ThunderRoll,

    /// <summary>Thunder strike cue.</summary>
    ThunderStrike,

    /// <summary>Rain loop cue.</summary>
    RainLoop,

    /// <summary>Weather end cue.</summary>
    WeatherEnd,

    /// <summary>Spinner flip cue.</summary>
    SpinnerFlip,

    /// <summary>Fade out cue.</summary>
    FadeOut,

    /// <summary>Chain rattle cue.</summary>
    ChainRattle,

    /// <summary>Chain break cue.</summary>
    ChainBreak,

    /// <summary>Board turn warning cue.</summary>
    BoardTurnWarning,

    /// <summary>Anchor hold cue.</summary>
    AnchorHold,

    /// <summary>Target mode cue.</summary>
    TargetMode,

    /// <summary>Target pick cue.</summary>
    TargetPick,

    /// <summary>Target cancel cue.</summary>
    TargetCancel,

    /// <summary>Revive cue.</summary>
    Revive,

    /// <summary>Boss damage cue.</summary>
    BossDamage,

    /// <summary>Boss phase two cue.</summary>
    BossPhaseTwo,

    /// <summary>Boss countdown tick cue.</summary>
    BossCountdownTick,

    /// <summary>Boss defeated cue.</summary>
    BossDefeated,

    /// <summary>Mole king intro cue.</summary>
    MoleKingIntro,

    /// <summary>Mole king telegraph cue.</summary>
    MoleKingTelegraph,

    /// <summary>Mole king steal cue.</summary>
    MoleKingSteal,

    /// <summary>Mole king hurt cue.</summary>
    MoleKingHurt,

    /// <summary>Mole king bonk cue.</summary>
    MoleKingBonk,

    /// <summary>Letter return cue.</summary>
    LetterReturn,

    /// <summary>Mole king enraged cue.</summary>
    MoleKingEnraged,

    /// <summary>Mole king defeat cue.</summary>
    MoleKingDefeat,

    /// <summary>Ice dragon intro cue.</summary>
    IceDragonIntro,

    /// <summary>Ice dragon telegraph cue.</summary>
    IceDragonTelegraph,

    /// <summary>Ice dragon breath cue.</summary>
    IceDragonBreath,

    /// <summary>Ice dragon hurt cue.</summary>
    IceDragonHurt,

    /// <summary>Ice dragon enraged cue.</summary>
    IceDragonEnraged,

    /// <summary>Ice dragon defeat cue.</summary>
    IceDragonDefeat,

    /// <summary>Fire dragon arrival cue.</summary>
    FireDragonArrival,

    /// <summary>Fire dragon inhale cue.</summary>
    FireDragonInhale,

    /// <summary>Fire dragon breath cue.</summary>
    FireDragonBreath,

    /// <summary>Fire dragon interrupted cue.</summary>
    FireDragonInterrupted,

    /// <summary>Fire dragon hurt cue.</summary>
    FireDragonHurt,

    /// <summary>Fire dragon enraged cue.</summary>
    FireDragonEnraged,

    /// <summary>Fire dragon flee cue.</summary>
    FireDragonFlee,

    /// <summary>Thunderbird intro cue.</summary>
    ThunderbirdIntro,

    /// <summary>Thunderbird hover loop cue.</summary>
    ThunderbirdHoverLoop,

    /// <summary>Thunderbird telegraph cue.</summary>
    ThunderbirdTelegraph,

    /// <summary>Thunderbird gust cue.</summary>
    ThunderbirdGust,

    /// <summary>Thunderbird hurt cue.</summary>
    ThunderbirdHurt,

    /// <summary>Thunderbird enraged cue.</summary>
    ThunderbirdEnraged,

    /// <summary>Thunderbird defeat cue.</summary>
    ThunderbirdDefeat,

    /// <summary>Sphinx arrival cue.</summary>
    SphinxArrival,

    /// <summary>Sphinx tell cue.</summary>
    SphinxTell,

    /// <summary>Sphinx hit cue.</summary>
    SphinxHit,

    /// <summary>Sphinx hurt cue.</summary>
    SphinxHurt,

    /// <summary>Sphinx rage cue.</summary>
    SphinxRage,

    /// <summary>Sphinx defeat cue.</summary>
    SphinxDefeat,

    /// <summary>Gearmaster arrival cue.</summary>
    SteampunkRobotArrival,

    /// <summary>Gearmaster tell cue.</summary>
    SteampunkRobotTell,

    /// <summary>Gearmaster hit cue.</summary>
    SteampunkRobotHit,

    /// <summary>Gearmaster hurt cue.</summary>
    SteampunkRobotHurt,

    /// <summary>Gearmaster rage cue.</summary>
    SteampunkRobotRage,

    /// <summary>Gearmaster defeat cue.</summary>
    SteampunkRobotDefeat,

    /// <summary>Wizard arrival cue.</summary>
    WizardArrival,

    /// <summary>Wizard tell cue.</summary>
    WizardTell,

    /// <summary>Wizard hit cue.</summary>
    WizardHit,

    /// <summary>Wizard hurt cue.</summary>
    WizardHurt,

    /// <summary>Wizard rage cue.</summary>
    WizardRage,

    /// <summary>Wizard defeat cue.</summary>
    WizardDefeat,

    /// <summary>Alien UFO arrival cue.</summary>
    AlienUfoArrival,

    /// <summary>Alien UFO tell cue.</summary>
    AlienUfoTell,

    /// <summary>Alien UFO hit cue.</summary>
    AlienUfoHit,

    /// <summary>Alien UFO hurt cue.</summary>
    AlienUfoHurt,

    /// <summary>Alien UFO rage cue.</summary>
    AlienUfoRage,

    /// <summary>Alien UFO defeat cue.</summary>
    AlienUfoDefeat,

    /// <summary>Glitch Virus arrival cue.</summary>
    GlitchVirusArrival,

    /// <summary>Glitch Virus tell cue.</summary>
    GlitchVirusTell,

    /// <summary>Glitch Virus hit cue.</summary>
    GlitchVirusHit,

    /// <summary>Glitch Virus hurt cue.</summary>
    GlitchVirusHurt,

    /// <summary>Glitch Virus rage cue.</summary>
    GlitchVirusRage,

    /// <summary>Glitch Virus defeat cue.</summary>
    GlitchVirusDefeat,

    /// <summary>Black Panther arrival cue.</summary>
    BlackPantherArrival,

    /// <summary>Black Panther tell cue.</summary>
    BlackPantherTell,

    /// <summary>Black Panther hit cue.</summary>
    BlackPantherHit,

    /// <summary>Black Panther hurt cue.</summary>
    BlackPantherHurt,

    /// <summary>Black Panther rage cue.</summary>
    BlackPantherRage,

    /// <summary>Black Panther defeat cue.</summary>
    BlackPantherDefeat,

    /// <summary>Giant Octopus arrival cue.</summary>
    GiantOctopusArrival,

    /// <summary>Giant Octopus tell cue.</summary>
    GiantOctopusTell,

    /// <summary>Giant Octopus hit cue.</summary>
    GiantOctopusHit,

    /// <summary>Giant Octopus hurt cue.</summary>
    GiantOctopusHurt,

    /// <summary>Giant Octopus rage cue.</summary>
    GiantOctopusRage,

    /// <summary>Giant Octopus defeat cue.</summary>
    GiantOctopusDefeat,

    /// <summary>Jester in the Box arrival cue.</summary>
    JesterInTheBoxArrival,

    /// <summary>Jester in the Box tell cue.</summary>
    JesterInTheBoxTell,

    /// <summary>Jester in the Box hit cue.</summary>
    JesterInTheBoxHit,

    /// <summary>Jester in the Box hurt cue.</summary>
    JesterInTheBoxHurt,

    /// <summary>Jester in the Box rage cue.</summary>
    JesterInTheBoxRage,

    /// <summary>Jester in the Box defeat cue.</summary>
    JesterInTheBoxDefeat,

    /// <summary>Roaming dragon arrive cue.</summary>
    VisitDragonArrive,

    /// <summary>Roaming dragon act cue.</summary>
    VisitDragonAct,

    /// <summary>Roaming dragon leave cue.</summary>
    VisitDragonLeave,

    /// <summary>Roaming frost-dragon arrive cue.</summary>
    VisitFrostDragonArrive,

    /// <summary>Roaming frost-dragon act cue.</summary>
    VisitFrostDragonAct,

    /// <summary>Roaming frost-dragon leave cue.</summary>
    VisitFrostDragonLeave,

    /// <summary>Roaming storm-drake arrive cue.</summary>
    VisitStormDrakeArrive,

    /// <summary>Roaming storm-drake act cue.</summary>
    VisitStormDrakeAct,

    /// <summary>Roaming storm-drake leave cue.</summary>
    VisitStormDrakeLeave,

    /// <summary>Roaming bone-wyrm arrive cue.</summary>
    VisitBoneWyrmArrive,

    /// <summary>Roaming bone-wyrm act cue.</summary>
    VisitBoneWyrmAct,

    /// <summary>Roaming bone-wyrm leave cue.</summary>
    VisitBoneWyrmLeave,

    /// <summary>Roaming void-dragon arrive cue.</summary>
    VisitVoidDragonArrive,

    /// <summary>Roaming void-dragon act cue.</summary>
    VisitVoidDragonAct,

    /// <summary>Roaming void-dragon leave cue.</summary>
    VisitVoidDragonLeave,

    /// <summary>Roaming mole arrive cue.</summary>
    VisitMoleArrive,

    /// <summary>Roaming mole act cue.</summary>
    VisitMoleAct,

    /// <summary>Roaming mole leave cue.</summary>
    VisitMoleLeave,

    /// <summary>Roaming panther arrive cue.</summary>
    VisitPantherArrive,

    /// <summary>Roaming panther act cue.</summary>
    VisitPantherAct,

    /// <summary>Roaming panther leave cue.</summary>
    VisitPantherLeave,

    /// <summary>Roaming spider arrive cue.</summary>
    VisitSpiderArrive,

    /// <summary>Roaming spider act cue.</summary>
    VisitSpiderAct,

    /// <summary>Roaming spider leave cue.</summary>
    VisitSpiderLeave,

    /// <summary>Roaming sloth arrive cue.</summary>
    VisitSlothArrive,

    /// <summary>Roaming sloth act cue.</summary>
    VisitSlothAct,

    /// <summary>Roaming sloth leave cue.</summary>
    VisitSlothLeave,

    /// <summary>Roaming monkey arrive cue.</summary>
    VisitMonkeyArrive,

    /// <summary>Roaming monkey act cue.</summary>
    VisitMonkeyAct,

    /// <summary>Roaming monkey leave cue.</summary>
    VisitMonkeyLeave,

    /// <summary>Roaming toucan arrive cue.</summary>
    VisitToucanArrive,

    /// <summary>Roaming toucan act cue.</summary>
    VisitToucanAct,

    /// <summary>Roaming toucan leave cue.</summary>
    VisitToucanLeave,

    /// <summary>Roaming snake arrive cue.</summary>
    VisitSnakeArrive,

    /// <summary>Roaming snake act cue.</summary>
    VisitSnakeAct,

    /// <summary>Roaming snake leave cue.</summary>
    VisitSnakeLeave,

    /// <summary>Roaming ants arrive cue.</summary>
    VisitAntsArrive,

    /// <summary>Roaming ants act cue.</summary>
    VisitAntsAct,

    /// <summary>Roaming ants leave cue.</summary>
    VisitAntsLeave,

    /// <summary>Roaming raccoon arrive cue.</summary>
    VisitRaccoonArrive,

    /// <summary>Roaming raccoon act cue.</summary>
    VisitRaccoonAct,

    /// <summary>Roaming raccoon leave cue.</summary>
    VisitRaccoonLeave,

    /// <summary>Roaming yeti arrive cue.</summary>
    VisitYetiArrive,

    /// <summary>Roaming yeti act cue.</summary>
    VisitYetiAct,

    /// <summary>Roaming yeti leave cue.</summary>
    VisitYetiLeave,

    /// <summary>Roaming sandworm arrive cue.</summary>
    VisitSandwormArrive,

    /// <summary>Roaming sandworm act cue.</summary>
    VisitSandwormAct,

    /// <summary>Roaming sandworm leave cue.</summary>
    VisitSandwormLeave,

    /// <summary>Roaming golem arrive cue.</summary>
    VisitGolemArrive,

    /// <summary>Roaming golem act cue.</summary>
    VisitGolemAct,

    /// <summary>Roaming golem leave cue.</summary>
    VisitGolemLeave,

    /// <summary>Roaming bats arrive cue.</summary>
    VisitBatsArrive,

    /// <summary>Roaming bats act cue.</summary>
    VisitBatsAct,

    /// <summary>Roaming bats leave cue.</summary>
    VisitBatsLeave,

    /// <summary>Roaming ufo arrive cue.</summary>
    VisitUfoArrive,

    /// <summary>Roaming ufo act cue.</summary>
    VisitUfoAct,

    /// <summary>Roaming ufo leave cue.</summary>
    VisitUfoLeave,

    /// <summary>Roaming phoenix arrive cue.</summary>
    VisitPhoenixArrive,

    /// <summary>Roaming phoenix act cue.</summary>
    VisitPhoenixAct,

    /// <summary>Roaming phoenix leave cue.</summary>
    VisitPhoenixLeave,

    /// <summary>Roaming fairy arrive cue.</summary>
    VisitFairyArrive,

    /// <summary>Roaming fairy act cue.</summary>
    VisitFairyAct,

    /// <summary>Roaming fairy leave cue.</summary>
    VisitFairyLeave,

    /// <summary>Roaming owl arrive cue.</summary>
    VisitOwlArrive,

    /// <summary>Roaming owl act cue.</summary>
    VisitOwlAct,

    /// <summary>Roaming owl leave cue.</summary>
    VisitOwlLeave,

    /// <summary>Earthquake weather stinger.</summary>
    SkyEarthquake,

    /// <summary>Tornado weather stinger.</summary>
    SkyTornado,

    /// <summary>Heatwave weather stinger.</summary>
    SkyHeatwave,

    /// <summary>Aurora weather stinger.</summary>
    SkyAurora,

    /// <summary>Rainbow weather stinger.</summary>
    SkyRainbow,
}
