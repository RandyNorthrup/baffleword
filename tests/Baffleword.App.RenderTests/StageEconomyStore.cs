// <copyright file="StageEconomyStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's economy in memory.
/// </summary>
internal sealed class StageEconomyStore : IArcadeEconomyRepository
{
    public ArcadeEconomyState? State { get; set; }

    public int Saves { get; private set; }

    public Task<ArcadeEconomyState?> LoadAsync() => Task.FromResult(State);

    public Task SaveAsync(ArcadeEconomyState state, DateTime savedAtUtc)
    {
        State = state;
        Saves++;
        return Task.CompletedTask;
    }
}
