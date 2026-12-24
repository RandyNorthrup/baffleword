// <copyright file="LookParticles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// A look's own ambient particles: its particle sheet (equal frames in a grid, in every variant the look has) and the
/// emitters that draw them, each moving its frames by one motion.
/// </summary>
/// <param name="Image">The sheet in each variant.</param>
/// <param name="Columns">The frames across.</param>
/// <param name="Rows">The frames down.</param>
/// <param name="Emitters">The emitters; at least one.</param>
public sealed record LookParticles(LookImageSet Image, int Columns, int Rows, IReadOnlyList<LookParticleEmitter> Emitters)
{
    /// <summary>Gets the number of frames on the sheet.</summary>
    public int FrameCount => Columns * Rows;
}
