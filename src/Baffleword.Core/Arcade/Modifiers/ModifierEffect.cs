// <copyright file="ModifierEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Something a tile modifier asks the session to do from one of its hooks. Hooks return effects instead of changing the
/// session themselves, so every change a modifier makes is applied in one place, in order, and reported to the screen
/// (<see cref="AppliedModifierEffect"/>) to animate.
/// </summary>
/// <remarks>
/// The effects are the M7 content's vocabulary: <see cref="TimeChangeEffect"/> (Clock +5 s, a Bomb's −time),
/// <see cref="ScoreBonusEffect"/> (a defused Bomb), <see cref="CoinsEffect"/> (the Coin tile),
/// <see cref="PlaceModifierEffect"/> (vines spreading), <see cref="ClearModifierEffect"/> (ice thawed, vines cut),
/// <see cref="SetModifierStateEffect"/> (an ice layer cracked, a fuse burning down) and <see cref="ChangeFaceEffect"/>
/// (a Spinner turning to its next face, neighbors scrambled by an explosion).
/// </remarks>
public abstract record ModifierEffect
{
    /// <summary>
    /// Gets the square the effect changes, for the screen to mark; <see langword="null"/> for an effect on the session
    /// (time, score, coins).
    /// </summary>
    public virtual TilePosition? Square => null;
}
