// <copyright file="VisitorArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>The visitor's authored approach, interaction, strike and departure.</summary>
/// <param name="Approach">The sheet that plays as it arrives.</param>
/// <param name="Active">The sheet that plays while it stays.</param>
/// <param name="Strike">The sheet that plays when it acts.</param>
/// <param name="Leave">The sheet that plays as it goes.</param>
public sealed record VisitorArt(string Approach, string Active, string Strike, string Leave)
{
    /// <summary>Finds the appropriate motion for this visitor.</summary>
    /// <param name="creature">Roster entry.</param>
    /// <returns>Its four sheet bindings.</returns>
    public static VisitorArt For(RoamingCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        string sheet = "visit_" + creature.Id.Replace('-', '_');
        return creature.Id switch
        {
            "dragon" => new("dragon_flight_loop", "dragon_inhale", "dragon_breath_loop", "dragon_flee"),
            "mole" => new("mole_burrow_trail", "mole_pop_up_steal", "mole_burrow_trail", "mole_bonked"),
            "sloth" => new("sloth_lower_from_vine", "sloth_crawl_loop", "sloth_eat", "sloth_panic_leave"),
            "spider" => new("spider_descend", "spider_idle_loop", "spider_spin_web", "spider_retreat"),
            "panther" => new("panther_eyes_loop", "panther_eyes_loop", "panther_pounce", "panther_hiss_retreat"),
            "ufo" => new("alien_ufo_telegraph", "alien_ufo_idle_loop", "alien_ufo_attack", "alien_ufo_hurt"),
            _ => new(sheet, sheet, sheet, sheet),
        };
    }

    /// <summary>Gets the exact sheet and clip for a state transition.</summary>
    /// <param name="phase">Encounter state.</param>
    /// <returns>Bound sheet and frame range.</returns>
    public (string Sheet, SpriteClip Clip) Pose(VisitPhase phase)
    {
        string sheet = phase switch { VisitPhase.Approach => Approach, VisitPhase.Strike => Strike, VisitPhase.Leaving => Leave, _ => Active };
        if (sheet.StartsWith("visit_", StringComparison.Ordinal))
        {
            int frame = phase switch { VisitPhase.Approach => 0, VisitPhase.Leaving or VisitPhase.Strike => 2, _ => 1 };
            return (sheet, SpriteClip.Range(frame, frame));
        }

        return (sheet, phase is VisitPhase.Active or VisitPhase.Approach ? SpriteClip.Loop : SpriteClip.Once);
    }

    /// <summary>The sheets required for this creature's body and its interaction with the board.</summary>
    /// <param name="id">Visitor id.</param>
    /// <returns>Only the sheets this visitor can use.</returns>
    public IReadOnlyList<string> Sheets(string id)
    {
        string[] details = id switch
        {
            "dragon" => ["dragon_wing_shadow", "dragon_landing", "dragon_landing_dust_back", "dragon_landing_dust", "dragon_flame_jet", "dragon_burning_tile_loop", "dragon_hurt"],
            "mole" => ["mole_trail_decal", "mole_hole_tile", "mole_letter_return"],
            "panther" => ["panther_claw_slash", "panther_shredded_tile"],
            "spider" => ["spider_web_3x3", "spider_web_3x3_damaged", "spider_web_3x3_broken", "spider_web_bridge"],
            "sloth" => ["sloth_vine_segment"],
            _ => [],
        };
        return [.. new[] { Approach, Active, Strike, Leave }.Concat(details).Distinct(StringComparer.Ordinal)];
    }
}
