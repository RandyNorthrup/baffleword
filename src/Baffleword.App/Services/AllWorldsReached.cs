// <copyright file="AllWorldsReached.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// World progress in which every world counts as reached, so the title shows every world's easter-egg prop: for
/// previews and tests, where the game uses <see cref="ArcadeWorldProgress"/>. It never changes.
/// </summary>
public sealed class AllWorldsReached : IWorldProgress
{
    /// <inheritdoc/>
    /// <remarks>Never raised: every world is reached from the start.</remarks>
    public event EventHandler? Changed
    {
        add
        {
            // Nothing to follow: progress never changes.
        }

        remove
        {
            // Nothing was followed.
        }
    }

    /// <inheritdoc/>
    /// <remarks>The shipped Arcade's worlds.</remarks>
    public IReadOnlyList<string> Worlds { get; } = [.. Core.Arcade.ArcadeCatalog.Default.Worlds.Select(world => world.LookId)];

    /// <inheritdoc/>
    public int PlayerLevel => 99;

    /// <inheritdoc/>
    public bool HasMastered(string worldId) => HasReached(worldId);

    /// <inheritdoc/>
    public bool HasReached(string worldId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return true;
    }
}
