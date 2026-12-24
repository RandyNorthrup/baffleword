// <copyright file="InMemoryArcadeEconomyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's economy in memory. Its next write can be held open until the test releases it, and its writes can be
/// made to fail; a write lands (its state is stored) only as it completes, as a database's commit does.
/// </summary>
internal sealed class InMemoryArcadeEconomyRepository : IArcadeEconomyRepository
{
    private TaskCompletionSource? _next;
    private TaskCompletionSource? _held;

    public ArcadeEconomyState? State { get; set; }

    public int Saves { get; private set; }

    public int FailingWrites { get; set; }

    public Task<ArcadeEconomyState?> LoadAsync() => Task.FromResult(State);

    public async Task SaveAsync(ArcadeEconomyState state, DateTime savedAtUtc)
    {
        if (_next is { } gate)
        {
            _next = null;
            _held = gate;
            await gate.Task.ConfigureAwait(true);
        }

        if (FailingWrites > 0)
        {
            FailingWrites--;
            throw new IOException("The disk is full.");
        }

        State = state;
        Saves++;
    }

    public void HoldNextWrite() => _next = new TaskCompletionSource();

    public void Release() => (_held ?? throw new InvalidOperationException("No write is held.")).SetResult();
}
