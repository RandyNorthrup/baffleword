// <copyright file="ShippedAudioSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

/// <summary>
/// The expected tier (and trim) of every shipped audio file, and where to find the assets.
/// </summary>
internal static class ShippedAudioSpec
{
    private static readonly Lazy<AudioBank> _bank = new(LoadBank);

    private static readonly Lazy<AudioPack> _pack = new(LoadPack);

    public static IReadOnlyDictionary<string, (AssetTier Tier, double TrimDb)> Files { get; } = new Dictionary<string, (AssetTier, double)>(StringComparer.Ordinal)
    {
        ["Sounds/tile_click_01.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/tile_click_02.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/word_valid.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/word_valid_long.ogg"] = (AssetTier.Feedback, 1),
        ["Sounds/word_valid_epic.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/word_invalid.ogg"] = (AssetTier.Feedback, -1),
        ["Sounds/timer_tick.ogg"] = (AssetTier.Subtle, 0),
        ["Sounds/timer_warning.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/round_start.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/round_end.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/achievement_unlock.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/new_high_score.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/button_hover.ogg"] = (AssetTier.Subtle, 0),
        ["Sounds/button_click.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/pause.ogg"] = (AssetTier.Feedback, -2),
        ["Sounds/resume.ogg"] = (AssetTier.Feedback, -2),
        ["Sounds/toast_whoosh.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/hint_chime.ogg"] = (AssetTier.Feedback, -1),
        ["Sounds/board_turn.ogg"] = (AssetTier.Ui, 1),
        ["Sounds/finish_sting.ogg"] = (AssetTier.Stinger, -2),
        ["Sounds/length_tick.ogg"] = (AssetTier.Subtle, 3),
        ["Sounds/board_cleared_fanfare.ogg"] = (AssetTier.Stinger, -1),

        // The ElevenLabs cues. Clock Freeze is peaky: the pipeline's 6 dB limiter
        // cap held it 2.55 LU under its tier.
        ["Sounds/slowmo_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/clock_freeze_use.ogg"] = (AssetTier.Feedback, -2.55),
        ["Sounds/plus15_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/shake_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/purchase_coin.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/cascade_tumble.ogg"] = (AssetTier.Subtle, 0),
        ["Sounds/level_failed.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/daily_complete.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/share_confirm.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/cipher_reveal.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/cipher_solved.ogg"] = (AssetTier.Feedback, 0),

        // The ElevenLabs cues for the consumables that had none.
        ["Sounds/torch_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/shears_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/defuse_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/pump_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/anchor_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wild_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/swap_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/hammer_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/lightning_rod_use.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_sphinx.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_sphinx_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/sphinx_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sphinx_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sphinx_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sphinx_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sphinx_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sphinx_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_steampunk_robot.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_steampunk_robot_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/steampunk_robot_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/steampunk_robot_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/steampunk_robot_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/steampunk_robot_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/steampunk_robot_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/steampunk_robot_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_wizard.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_wizard_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/wizard_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wizard_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wizard_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wizard_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wizard_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/wizard_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_alien_ufo.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_alien_ufo_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/alien_ufo_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/alien_ufo_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/alien_ufo_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/alien_ufo_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/alien_ufo_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/alien_ufo_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_glitch_virus.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_glitch_virus_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/glitch_virus_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/glitch_virus_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/glitch_virus_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/glitch_virus_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/glitch_virus_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/glitch_virus_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_black_panther.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_black_panther_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/black_panther_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/black_panther_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/black_panther_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/black_panther_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/black_panther_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/black_panther_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_giant_octopus.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_giant_octopus_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/giant_octopus_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/giant_octopus_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/giant_octopus_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/giant_octopus_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/giant_octopus_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/giant_octopus_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Music/boss_jester_in_the_box.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/boss_jester_in_the_box_phase2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Sounds/jester_in_the_box_arrival.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/jester_in_the_box_tell.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/jester_in_the_box_hit.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/jester_in_the_box_hurt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/jester_in_the_box_rage.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/jester_in_the_box_defeat.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ants_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ants_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ants_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bats_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bats_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bats_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bone_wyrm_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bone_wyrm_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_bone_wyrm_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_dragon_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_dragon_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_dragon_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_fairy_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_fairy_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_fairy_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_frost_dragon_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_frost_dragon_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_frost_dragon_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_golem_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_golem_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_golem_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_mole_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_mole_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_mole_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_monkey_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_monkey_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_monkey_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_owl_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_owl_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_owl_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_panther_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_panther_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_panther_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_phoenix_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_phoenix_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_phoenix_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_raccoon_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_raccoon_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_raccoon_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sandworm_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sandworm_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sandworm_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sloth_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sloth_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_sloth_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_snake_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_snake_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_snake_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_spider_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_spider_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_spider_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_storm_drake_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_storm_drake_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_storm_drake_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_toucan_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_toucan_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_toucan_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ufo_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ufo_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_ufo_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_void_dragon_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_void_dragon_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_void_dragon_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_yeti_act.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_yeti_arrive.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/visit_yeti_leave.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/sky_aurora.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/sky_earthquake.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/sky_heatwave.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/sky_rainbow.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/sky_tornado.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Music/boss_mole_king.ogg"] = (AssetTier.MusicLoop, 0.0),
        ["Music/boss_mole_king_phase2.ogg"] = (AssetTier.MusicLoop, 1.63),
        ["Music/boss_ice_dragon.ogg"] = (AssetTier.MusicLoop, 0.0),
        ["Music/boss_ice_dragon_phase2.ogg"] = (AssetTier.MusicLoop, 0.51),
        ["Music/boss_fire_dragon.ogg"] = (AssetTier.MusicLoop, 0.0),
        ["Music/boss_fire_dragon_phase2.ogg"] = (AssetTier.MusicLoop, 1.98),
        ["Music/boss_thunderbird.ogg"] = (AssetTier.MusicLoop, 0.0),
        ["Music/boss_thunderbird_phase2.ogg"] = (AssetTier.MusicLoop, 1.26),
        ["Sounds/clock_tile.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/coin_tile.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/coin_land_01.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/coin_land_02.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/coin_land_03.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/gem_shatter.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/gem_charge.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/frost_form.ogg"] = (AssetTier.Feedback, -1.25),
        ["Sounds/ice_crack_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_crack_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_crack_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_shatter.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_avalanche.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/ice_melt.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/vine_grow.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/vine_cut_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/vine_cut_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/intro_card_open.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/intro_card_close.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/bomb_fuse_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/bomb_fuse_warning.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/bomb_defuse.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/bomb_explode_01.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/bomb_explode_02.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/bomb_chain.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/lava_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/lava_ignite.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/burning_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/ash_settle.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/lava_cool.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/ash_crumble.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/opal_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/pearl_use.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/lightning_charged_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/lightning_chain.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/lightning_discharge.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/flood_rise.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/flood_drain.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/water_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/wind_gust_warning.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/wind_gust.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/tile_flip_01.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/tile_flip_02.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/tile_flip_03.ogg"] = (AssetTier.Ui, -1.32),
        ["Sounds/weather_warning.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/weather_warning_good.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/golden_hour.ogg"] = (AssetTier.Stinger, -2.07),
        ["Sounds/golden_hour_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/blizzard_start.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/blizzard_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/eruption_start.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/lava_bomb_fall.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/lava_bomb_impact.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/thunder_roll.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/thunder_strike_01.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/thunder_strike_02.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/rain_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/weather_end.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/spinner_flip.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/fade_out.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/chain_rattle.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/chain_break.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/board_turn_warning.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/anchor_hold.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/target_mode.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/target_pick.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/target_cancel.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/revive.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/boss_damage_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/boss_damage_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/boss_damage_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/boss_phase_two.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/boss_countdown_tick.ogg"] = (AssetTier.Ui, 0),
        ["Sounds/boss_defeated.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/mole_king_intro.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/mole_king_telegraph.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/mole_king_steal.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/mole_king_hurt_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/mole_king_hurt_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/mole_king_hurt_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/mole_king_bonk.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/letter_return.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/mole_king_enraged.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/mole_king_defeat.ogg"] = (AssetTier.ArcadeStinger, 0),
        ["Sounds/ice_dragon_intro.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/ice_dragon_telegraph.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/ice_dragon_breath.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/ice_dragon_hurt_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_dragon_hurt_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_dragon_hurt_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/ice_dragon_enraged.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/ice_dragon_defeat.ogg"] = (AssetTier.ArcadeStinger, 0),
        ["Sounds/fire_dragon_arrival.ogg"] = (AssetTier.ArcadeStinger, 0),
        ["Sounds/fire_dragon_inhale.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/fire_dragon_breath.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/fire_dragon_interrupted.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/fire_dragon_hurt_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/fire_dragon_hurt_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/fire_dragon_hurt_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/fire_dragon_enraged.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/fire_dragon_flee.ogg"] = (AssetTier.ArcadeStinger, 0),
        ["Sounds/thunderbird_intro.ogg"] = (AssetTier.ArcadeStinger, 0),
        ["Sounds/thunderbird_hover_loop.ogg"] = (AssetTier.ArcadeSubtle, 0),
        ["Sounds/thunderbird_telegraph.ogg"] = (AssetTier.ArcadeFeedback, 0),
        ["Sounds/thunderbird_gust.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/thunderbird_hurt_01.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/thunderbird_hurt_02.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/thunderbird_hurt_03.ogg"] = (AssetTier.Feedback, 0),
        ["Sounds/thunderbird_enraged.ogg"] = (AssetTier.Stinger, 0),
        ["Sounds/thunderbird_defeat.ogg"] = (AssetTier.Stinger, 0),
        ["Music/menu.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/focus_1.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/focus_2.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/focus_3.ogg"] = (AssetTier.MusicLoop, 0),
        ["Music/results_clear.ogg"] = (AssetTier.MusicStinger, 0),
        ["Music/new_high_score.ogg"] = (AssetTier.MusicStinger, 0),
    };

    /// <summary>
    /// Gets the files allowed to run longer than their tier, each with its own ceiling and the reason. Everything else
    /// about them (format, peak, loudness) is held to the tier.
    /// </summary>
    public static IReadOnlyDictionary<string, (TimeSpan MaxDuration, string Reason)> LongerThanTier { get; } = new Dictionary<string, (TimeSpan, string)>(StringComparer.Ordinal)
    {
        ["Sounds/board_turn.ogg"] = (TimeSpan.FromMilliseconds(650), "the wooden pieces settle for a moment after the quarter turn"),
        ["Sounds/length_tick.ogg"] = (TimeSpan.FromMilliseconds(300), "the marimba hit rings briefly past the subtle tier's 200 ms"),
        ["Sounds/board_cleared_fanfare.ogg"] = (TimeSpan.FromMilliseconds(3000), "a cleared board waits 2.8 s for its fanfare before the round ends"),
        ["Sounds/slowmo_use.ogg"] = (TimeSpan.FromMilliseconds(1100), "the whoosh slows down like time stretching, for about a second"),
        ["Sounds/clock_freeze_use.ogg"] = (TimeSpan.FromMilliseconds(1100), "the ice crackles, then shimmers as the clock freezes"),
        ["Sounds/shake_use.ogg"] = (TimeSpan.FromMilliseconds(900), "the tiles rattle in their box while the board is shaken"),
        ["Sounds/purchase_coin.ogg"] = (TimeSpan.FromMilliseconds(900), "the coin clinks after the register's ka-ching"),
        ["Sounds/cascade_tumble.ogg"] = (TimeSpan.FromMilliseconds(650), "the tiles tumble and settle while the new letters drop in"),
        ["Sounds/level_failed.ogg"] = (TimeSpan.FromMilliseconds(1200), "two gentle falling notes ring out at a level's end"),
        ["Sounds/daily_complete.ogg"] = (TimeSpan.FromMilliseconds(1600), "the harp and bells resolve; a Daily is done once a day"),
        ["Sounds/cipher_solved.ogg"] = (TimeSpan.FromMilliseconds(1300), "the lock clicks open, then the chime shimmers"),
        ["Sounds/torch_use.ogg"] = (TimeSpan.FromMilliseconds(1350), "the wall of flame crosses the whole board, then sizzles"),
        ["Sounds/shears_use.ogg"] = (TimeSpan.FromMilliseconds(1150), "the shears snip their way across the board"),
        ["Sounds/defuse_use.ogg"] = (TimeSpan.FromMilliseconds(900), "three wire snips, one after another, with their sparks"),
        ["Sounds/pump_use.ogg"] = (TimeSpan.FromMilliseconds(1350), "the whirlpool swirls the flood away"),
        ["Sounds/anchor_use.ogg"] = (TimeSpan.FromMilliseconds(900), "the chains drop, then clatter to rest"),
        ["Sounds/wild_use.ogg"] = (TimeSpan.FromMilliseconds(950), "the swirl sparkles as the tile turns wild"),
        ["Sounds/lightning_rod_use.ogg"] = (TimeSpan.FromMilliseconds(1100), "the rod slides up, then charges with a crackle"),
    };

    public static string AssetsRoot { get; } = Path.Combine(FindRepositoryRoot(), "src", "Baffleword.App", "Assets");

    /// <summary>
    /// Gets the game's audio bank as the source tree holds it: the cue manifest <c>Assets/audio-cues.json</c> over the
    /// files in <c>Assets/Sounds</c> and <c>Assets/Music</c> and the pack <c>Assets/Audio/generated.pack</c> (the build
    /// packs exactly these into the game's assembly).
    /// </summary>
    public static AudioBank Bank => _bank.Value;

    /// <summary>
    /// Gets the longest a shipped file may run: its tier's limit, or its own exception (<see cref="LongerThanTier"/>).
    /// </summary>
    /// <param name="file">The file, as "Sounds/name" or "Music/name".</param>
    /// <returns>The ceiling.</returns>
    public static TimeSpan MaxDuration(string file) =>
        LongerThanTier.TryGetValue(file, out (TimeSpan MaxDuration, string Reason) exception) ? exception.MaxDuration : Files[file].Tier.MaxDuration;

    // Lists every shipped file, loose or in the pack, as "Sounds/name" or "Music/name".
    public static IReadOnlyList<string> EnumerateShippedFiles()
    {
        List<string> files = [.. _pack.Value.Files];
        foreach (string folder in new[] { "Sounds", "Music" })
        {
            string directory = Path.Combine(AssetsRoot, folder);
            files.AddRange(Directory.EnumerateFiles(directory)
                .Select(Path.GetFileName)
                .Where(name => name is not null && !name.StartsWith('.'))
                .Select(name => $"{folder}/{name}"));
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }

    private static string FullPath(string relative) => Path.Combine(AssetsRoot, relative.Replace('/', Path.DirectorySeparatorChar));

    private static AudioBank LoadBank()
    {
        using FileStream manifest = File.OpenRead(Path.Combine(AssetsRoot, "audio-cues.json"));
        return AudioBank.Load(manifest, file => File.Exists(FullPath(file)) ? File.OpenRead(FullPath(file)) : _pack.Value.Open(file));
    }

    private static AudioPack LoadPack()
    {
        using FileStream stream = File.OpenRead(Path.Combine(AssetsRoot, "Audio", "generated.pack"));
        return AudioPack.Read(stream);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found above the test output directory.");
    }
}
