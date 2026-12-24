// <copyright file="BossNotice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A moment of a boss fight a tick reports: a telegraph starting, or an attack landing.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Attacks">The attacks telegraphed or made.</param>
/// <param name="Squares">The squares an attack changed (none for a telegraph).</param>
/// <param name="At">The play time it happened at.</param>
public sealed record BossNotice(BossNoticeKind Kind, IReadOnlyList<BossAttack> Attacks, IReadOnlyList<TilePosition> Squares, TimeSpan At)
{
    /// <summary>
    /// Gets the found word the attack took back, with its points (the Wizard's theft); <see langword="null"/> otherwise.
    /// </summary>
    public ArcadeWord? Stolen { get; init; }
}
