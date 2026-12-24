// <copyright file="ArcadeLevelSaved.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A Level Run level, saved.
/// </summary>
/// <param name="Record">The level's progress after the save: its best stars and score, plays and clears.</param>
/// <param name="Progress">Where the player stands in every world after the save.</param>
/// <param name="Events">The achievement counter events the level made (<see cref="ArcadeEvents"/>), in order.</param>
public sealed record ArcadeLevelSaved(ArcadeLevelRecord Record, WorldProgress Progress, IReadOnlyList<ArcadeCounterEvent> Events);
