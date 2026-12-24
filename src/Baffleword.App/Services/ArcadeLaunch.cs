// <copyright file="ArcadeLaunch.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Random;

/// <summary>
/// What the Arcade hub asks the Arcade game screen to play: a world's Level Run or an Endless run, on a seed. The hub
/// sets it and the game screen reads it as it opens (the screen is built by the container, so it can't be handed one).
/// </summary>
public sealed class ArcadeLaunch
{
    /// <summary>Gets the run to play next; Verdant Meadow's Level Run on a new seed until the hub picks one.</summary>
    public ArcadeLaunchRequest Current { get; private set; } = ArcadeLaunchRequest.LevelRun("meadow", BoardSeed.CreateRandom());

    /// <summary>
    /// Picks the run the game screen plays next.
    /// </summary>
    /// <param name="request">The run.</param>
    public void Request(ArcadeLaunchRequest request) => Current = request ?? throw new ArgumentNullException(nameof(request));
}
