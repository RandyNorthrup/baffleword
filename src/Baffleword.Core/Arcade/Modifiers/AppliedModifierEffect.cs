// <copyright file="AppliedModifierEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One modifier effect as the session handled it: where it came from, which hook asked for it, and whether it changed
/// anything. The screen animates the applied ones.
/// </summary>
/// <param name="Source">The square of the tile whose modifier asked for the effect.</param>
/// <param name="ModifierId">The modifier's id.</param>
/// <param name="Trigger">The hook that returned the effect.</param>
/// <param name="Effect">The effect.</param>
/// <param name="Applied">
/// Whether the effect changed the session; <see langword="false"/> when it was refused, for example a face the die does
/// not have or a modifier placed on a square that already has one.
/// </param>
public sealed record AppliedModifierEffect(TilePosition Source, string ModifierId, ModifierTrigger Trigger, ModifierEffect Effect, bool Applied)
{
    /// <summary>
    /// Gets the id of the tile on the effect's square when the session applied it (the tile whose face it changed, for
    /// one), so the screen can follow the tile itself, wherever a later change in the same tick takes it;
    /// <see langword="null"/> when the effect names no square or wasn't applied.
    /// </summary>
    public int? TileId { get; init; }
}
