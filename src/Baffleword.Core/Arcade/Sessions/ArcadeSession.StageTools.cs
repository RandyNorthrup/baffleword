// <copyright file="ArcadeSession.StageTools.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Stage-wide visibility and protection tools.</summary>
public sealed partial class ArcadeSession
{
    private bool _wardReady;

    /// <summary>Gets a value indicating whether a lantern lights this stage.</summary>
    public bool LanternLit { get; private set; }

    /// <summary>Gets a value indicating whether the next dragon breath is guarded.</summary>
    public bool ShieldReady => _wardReady;

    /// <summary>Cancels the next active or scheduled earthquake.</summary>
    /// <returns>Whether a quake was stopped.</returns>
    internal bool BraceForQuake() => _weather.CancelNext(WeatherKind.Earthquake);

    /// <summary>Removes sand and fog and ends a running sandstorm.</summary>
    /// <returns>Whether the tool did anything.</returns>
    internal bool VacuumSand()
    {
        bool changed = _weather.CancelNext(WeatherKind.Sandstorm, activeOnly: true);
        foreach (TilePosition square in Board.Positions)
        {
            ArcadeTile tile = Board.TileAt(square);
            if (tile.Modifier?.Id is "buried-sand" or "quicksand" or "fog")
            {
                Board.Replace(square, tile with { Modifier = null, ModifierState = default });
                changed = true;
            }
        }

        RefreshBoardPrompts();
        return changed;
    }

    /// <summary>Raises a shield only when a dragon can threaten this stage.</summary>
    /// <returns>Whether a shield was raised.</returns>
    internal bool ArmShield()
    {
        if (ShieldReady)
        {
            return false;
        }

        bool dragon = Boss?.Boss.Id is "fire-dragon" or "ice-dragon" || Visits?.Creature?.Family == "dragon" || Visits?.Next?.Family == "dragon";
        bool meteors = _weather.Active.Contains(WeatherKind.MeteorShower) || Rules.Weather.Any(w => w.Kind == WeatherKind.MeteorShower) || Rules.Mode == ArcadeMode.Endless;
        _wardReady = dragon || meteors;
        return _wardReady;
    }

    /// <summary>Reveals hidden letters through the end of the stage.</summary>
    /// <returns>The response of an active visitor.</returns>
    internal IReadOnlyList<VisitNotice> LightLantern()
    {
        LanternLit = true;
        return VisitTool("lantern");
    }

    /// <summary>Turns every non-LIVE Retro TV to its paying channel.</summary>
    /// <returns>The number of changed sets.</returns>
    internal int TuneTelevisions()
    {
        int changed = 0;
        foreach (TilePosition position in Board.Positions)
        {
            ArcadeTile tile = Board.TileAt(position);
            if (tile.Has("retro-tv") && tile.ModifierState.Charges % 3 != 0)
            {
                Board.Replace(position, tile with { ModifierState = new ModifierState(0, TimeSpan.Zero) { ChannelHold = TimeSpan.FromSeconds(10) } });
                changed++;
            }
        }

        return changed;
    }

    /// <summary>Applies a visitor counter and records its rewards.</summary>
    /// <param name="id">Tool identifier.</param>
    /// <returns>Feedback for that action.</returns>
    internal IReadOnlyList<VisitNotice> VisitTool(string id)
    {
        IReadOnlyList<VisitNotice> notices = Visits?.UseTool(id, Board) ?? [];
        AwardVisit(notices);
        return notices;
    }
}
