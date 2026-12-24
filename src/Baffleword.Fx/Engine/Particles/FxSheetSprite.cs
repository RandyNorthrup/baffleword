// <copyright file="FxSheetSprite.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A particle drawn from a scene's particle sheet: one frame, or two frames it alternates (a wing's flap, a petal's
/// tumble) at its emitter's <see cref="FxEmitterSpec.AlternateRate"/>.
/// </summary>
/// <param name="Frame">The frame, counted from 0 in reading order.</param>
/// <param name="Alternate">The frame it alternates with, counted from 0, or -1 for none.</param>
public readonly record struct FxSheetSprite(int Frame, int Alternate = -1)
{
    /// <summary>Gets a value indicating whether the sprite alternates two frames.</summary>
    public bool Alternates => Alternate >= 0;
}
