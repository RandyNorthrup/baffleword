// <copyright file="FakeWorldProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Baffleword.App.Services;

/// <summary>
/// World progress a test moves on: the shipped Arcade's worlds in world order, the first one reached until a test
/// reaches more (as a new player's progress reads), and <see cref="Changed"/> raised on every change.
/// </summary>
internal sealed class FakeWorldProgress : IWorldProgress
{
    private readonly HashSet<string> _reached = new(StringComparer.Ordinal);

    public FakeWorldProgress(params string[] reached)
    {
        Worlds = [.. Core.Arcade.ArcadeCatalog.Default.Worlds.Select(world => world.LookId)];
        _reached.UnionWith(reached.Length > 0 ? reached : [Worlds[0]]);
    }

    public event EventHandler? Changed;

    public IReadOnlyList<string> Worlds { get; }

    public bool HasReached(string worldId) => _reached.Contains(worldId);

    /// <summary>Reaches worlds, as saving a level that unlocks them would.</summary>
    /// <param name="worldIds">The worlds' look ids.</param>
    public void Reach(params string[] worldIds)
    {
        _reached.UnionWith(worldIds);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reaches every world.</summary>
    public void ReachAll() => Reach([.. Worlds]);
}
