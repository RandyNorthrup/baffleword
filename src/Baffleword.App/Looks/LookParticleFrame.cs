// <copyright file="LookParticleFrame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Fx.Engine;

/// <summary>
/// A frame of a look's particle sheet as look.json names it: counted from 1 in reading order, alone or with the frame
/// it alternates with.
/// </summary>
/// <param name="Frame">The frame, counted from 1.</param>
/// <param name="Alternate">The frame it alternates with, counted from 1, or <see langword="null"/> for none.</param>
public readonly record struct LookParticleFrame(int Frame, int? Alternate)
{
    /// <summary>
    /// Gets the frame as the effects engine counts it.
    /// </summary>
    /// <returns>The sheet sprite, counted from 0.</returns>
    public FxSheetSprite ToSprite() => new(Frame - 1, Alternate is { } alternate ? alternate - 1 : -1);
}
