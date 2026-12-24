// <copyright file="FakeGameSession.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.App.Services;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// An in-memory <see cref="IGameSession"/> that records every selection.
/// </summary>
internal sealed class FakeGameSession : IGameSession
{
    public FakeGameSession()
        : this(GameSetup.Tournament(GameMode.Standard))
    {
    }

    public FakeGameSession(GameSetup current)
    {
        CurrentSetup = current;
    }

    public GameSetup CurrentSetup { get; set; }

    public GameSetup? LastSetup { get; set; }

    public Dictionary<PlayStyle, GameSetup> LastByStyle { get; } = [];

    public List<GameSetup> Selected { get; } = [];

    public Task SelectAsync(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        Selected.Add(setup);
        CurrentSetup = setup;
        LastSetup = setup;
        LastByStyle[setup.Style] = setup;
        return Task.CompletedTask;
    }

    public Task<GameSetup?> LoadLastSetupAsync() => Task.FromResult(LastSetup);

    public Task<GameSetup?> LoadLastSetupAsync(PlayStyle style) => Task.FromResult(LastByStyle.GetValueOrDefault(style));
}
