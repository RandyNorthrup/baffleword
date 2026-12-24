// <copyright file="BossArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// A boss's sheets by what they play: its idle loop, its telegraph (a wind-up and a held peak), its attack,
/// its hurt, its enraged transition and loop, its defeat (ending on an empty frame) and the effect its attack throws.
/// </summary>
/// <param name="Idle">The idle loop.</param>
/// <param name="Telegraph">The telegraph, with its <c>windup</c> and <c>hold_loop</c> segments.</param>
/// <param name="Attack">The attack, its impact frame marked.</param>
/// <param name="Hurt">The hurt, restarted on frame 2 when words come faster.</param>
/// <param name="Enraged">The enraged sheet, with its <c>transition</c> and <c>loop</c> segments.</param>
/// <param name="Defeat">The defeat, to an empty last frame.</param>
/// <param name="Effect">The attack's effect sheet, played at the impact.</param>
public sealed record BossArt(string Idle, string Telegraph, string Attack, string Hurt, string Enraged, string Defeat, string Effect)
{
    /// <summary>The frame a hurt restarts on when a word lands while it plays (frame 2, counted from 1).</summary>
    public const int HurtRestartFrame = 2;

    /// <summary>Gets every sheet the boss draws, for its pack.</summary>
    public IReadOnlyList<string> Sheets => [Idle, Telegraph, Attack, Hurt, Enraged, Defeat, Effect];

    /// <summary>
    /// Gets a boss's sheets.
    /// </summary>
    /// <param name="bossId">The boss's id.</param>
    /// <returns>Its sheets, or <see langword="null"/> for a boss with no art (none of the four).</returns>
    public static BossArt? For(string bossId) => bossId switch
    {
        "mole-king" => new("mole_king_idle_loop", "mole_king_telegraph", "mole_king_attack", "mole_king_hurt", "mole_king_enraged", "mole_king_defeat", "mole_king_dirt_burst"),
        "ice-dragon" => new("ice_dragon_idle_loop", "ice_dragon_telegraph", "ice_dragon_attack", "ice_dragon_hurt", "ice_dragon_enraged", "ice_dragon_defeat", "ice_dragon_frost_breath"),
        "fire-dragon" => new("dragon_idle_loop", "dragon_inhale", "dragon_breath_loop", "dragon_hurt", "fire_dragon_enraged", "dragon_flee", "dragon_flame_jet"),
        "thunderbird" => new("thunderbird_idle_loop", "thunderbird_telegraph", "thunderbird_attack", "thunderbird_hurt", "thunderbird_enraged", "thunderbird_defeat", "thunderbird_wing_gust"),
        "sphinx" => Regional("sphinx", "sphinx_sand_blast"),
        "steampunk-robot" => Regional("steampunk_robot", "steampunk_robot_gear"),
        "wizard" => Regional("wizard", "wizard_spell_bolt"),
        "alien-ufo" => Regional("alien_ufo", "alien_ufo_tractor_beam"),
        "glitch-virus" => Regional("glitch_virus", "glitch_virus_glitch_burst"),
        "black-panther" => new("panther_eyes_loop", "panther_eyes_loop", "panther_pounce", "panther_hiss_retreat", "panther_eyes_loop", "panther_hiss_retreat", "panther_claw_slash"),
        "giant-octopus" => Regional("giant_octopus", "giant_octopus_tentacle_grab"),
        "jester-in-the-box" => Regional("jester_in_the_box", "jester_in_the_box_pie_splat"),
        _ => null,
    };

    private static BossArt Regional(string name, string effect) => new(
        name + "_idle_loop",
        name + "_telegraph",
        name + "_attack",
        name + "_hurt",
        name + "_enraged",
        name + "_defeat",
        effect);
}
