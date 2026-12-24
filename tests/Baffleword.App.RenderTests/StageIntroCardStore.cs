// <copyright file="StageIntroCardStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's intro cards seen, in memory: none at first, so every card a level calls for shows.
/// </summary>
internal sealed class StageIntroCardStore : IIntroCardStore
{
    public HashSet<string> Seen { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlySet<string>> LoadSeenAsync() => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(Seen, StringComparer.Ordinal));

    public Task MarkSeenAsync(string cardId, DateTime seenAtUtc)
    {
        Seen.Add(cardId);
        return Task.CompletedTask;
    }

    public Task ResetAsync()
    {
        Seen.Clear();
        return Task.CompletedTask;
    }
}
