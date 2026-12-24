// <copyright file="ShakeResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a Shake did: the squares whose tiles were rolled again (every tile without a modifier, in reading order; each
/// keeps its id and square), and how many times they were rolled again for board health.
/// </summary>
/// <param name="Rolled">The squares rolled again.</param>
/// <param name="HealthRerolls">The extra rolls board health needed.</param>
public sealed record ShakeResult(IReadOnlyList<TilePosition> Rolled, int HealthRerolls)
{
    /// <summary>Gets a Shake that changed nothing.</summary>
    public static ShakeResult None { get; } = new([], 0);
}
