// <copyright file="VisitorCues.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.Audio;
using Baffleword.Core.Arcade;

/// <summary>Character-specific sound for each visual phase of a visit.</summary>
internal static class VisitorCues
{
    private static readonly Dictionary<string, (SoundEffect Arrive, SoundEffect Act, SoundEffect Leave)> _cues = new(StringComparer.Ordinal)
    {
        ["dragon"] = (SoundEffect.VisitDragonArrive, SoundEffect.VisitDragonAct, SoundEffect.VisitDragonLeave),
        ["frost-dragon"] = (SoundEffect.VisitFrostDragonArrive, SoundEffect.VisitFrostDragonAct, SoundEffect.VisitFrostDragonLeave),
        ["storm-drake"] = (SoundEffect.VisitStormDrakeArrive, SoundEffect.VisitStormDrakeAct, SoundEffect.VisitStormDrakeLeave),
        ["bone-wyrm"] = (SoundEffect.VisitBoneWyrmArrive, SoundEffect.VisitBoneWyrmAct, SoundEffect.VisitBoneWyrmLeave),
        ["void-dragon"] = (SoundEffect.VisitVoidDragonArrive, SoundEffect.VisitVoidDragonAct, SoundEffect.VisitVoidDragonLeave),
        ["mole"] = (SoundEffect.VisitMoleArrive, SoundEffect.VisitMoleAct, SoundEffect.VisitMoleLeave),
        ["panther"] = (SoundEffect.VisitPantherArrive, SoundEffect.VisitPantherAct, SoundEffect.VisitPantherLeave),
        ["spider"] = (SoundEffect.VisitSpiderArrive, SoundEffect.VisitSpiderAct, SoundEffect.VisitSpiderLeave),
        ["sloth"] = (SoundEffect.VisitSlothArrive, SoundEffect.VisitSlothAct, SoundEffect.VisitSlothLeave),
        ["monkey"] = (SoundEffect.VisitMonkeyArrive, SoundEffect.VisitMonkeyAct, SoundEffect.VisitMonkeyLeave),
        ["toucan"] = (SoundEffect.VisitToucanArrive, SoundEffect.VisitToucanAct, SoundEffect.VisitToucanLeave),
        ["snake"] = (SoundEffect.VisitSnakeArrive, SoundEffect.VisitSnakeAct, SoundEffect.VisitSnakeLeave),
        ["ants"] = (SoundEffect.VisitAntsArrive, SoundEffect.VisitAntsAct, SoundEffect.VisitAntsLeave),
        ["raccoon"] = (SoundEffect.VisitRaccoonArrive, SoundEffect.VisitRaccoonAct, SoundEffect.VisitRaccoonLeave),
        ["yeti"] = (SoundEffect.VisitYetiArrive, SoundEffect.VisitYetiAct, SoundEffect.VisitYetiLeave),
        ["sandworm"] = (SoundEffect.VisitSandwormArrive, SoundEffect.VisitSandwormAct, SoundEffect.VisitSandwormLeave),
        ["golem"] = (SoundEffect.VisitGolemArrive, SoundEffect.VisitGolemAct, SoundEffect.VisitGolemLeave),
        ["bats"] = (SoundEffect.VisitBatsArrive, SoundEffect.VisitBatsAct, SoundEffect.VisitBatsLeave),
        ["ufo"] = (SoundEffect.VisitUfoArrive, SoundEffect.VisitUfoAct, SoundEffect.VisitUfoLeave),
        ["phoenix"] = (SoundEffect.VisitPhoenixArrive, SoundEffect.VisitPhoenixAct, SoundEffect.VisitPhoenixLeave),
        ["fairy"] = (SoundEffect.VisitFairyArrive, SoundEffect.VisitFairyAct, SoundEffect.VisitFairyLeave),
        ["owl"] = (SoundEffect.VisitOwlArrive, SoundEffect.VisitOwlAct, SoundEffect.VisitOwlLeave),
    };

    /// <summary>Chooses the cue for one encounter transition.</summary>
    /// <param name="notice">A visitor action.</param>
    /// <returns>The authored sound.</returns>
    public static SoundEffect For(VisitNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        var cues = _cues[notice.Creature.Id];
        return notice.Phase switch { VisitPhase.Approach => cues.Arrive, VisitPhase.Leaving => cues.Leave, _ => cues.Act };
    }
}
