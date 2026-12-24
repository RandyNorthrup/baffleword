// <copyright file="IWorldProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Which Arcade worlds the player has reached: the narrow service the title screen's world props and other screens
/// outside the Arcade read (UI_PRODUCTION.md, building block 5: a prop appears once the player has reached its world).
/// </summary>
public interface IWorldProgress
{
    /// <summary>
    /// Raised on the thread that saved a level, after the save, when the player's world progress may have changed.
    /// </summary>
    event EventHandler? ProgressChanged;

    /// <summary>Gets every world, in world order.</summary>
    IReadOnlyList<ArcadeWorld> Worlds { get; }

    /// <summary>
    /// Reads where the player stands in every world.
    /// </summary>
    /// <returns>The progress.</returns>
    Task<WorldProgress> GetWorldProgressAsync();
}
