// <copyright file="ModifierState.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The per-tile state a modifier keeps on the board: a count (ice layers, piñata hits, a bomb's fuse steps) and the
/// play time since the modifier was placed or last reset. A modifier reads it in its hooks and changes it only through
/// a <see cref="SetModifierStateEffect"/>.
/// </summary>
/// <param name="Charges">The modifier's count; its meaning is the modifier's own.</param>
/// <param name="Elapsed">The play time since the modifier was placed; the session adds every tick to it.</param>
public readonly record struct ModifierState(int Charges, TimeSpan Elapsed)
{
    /// <summary>Gets how much longer a tuned television holds its channel.</summary>
    public TimeSpan ChannelHold { get; init; }
}
