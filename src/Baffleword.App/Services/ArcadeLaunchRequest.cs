// <copyright file="ArcadeLaunchRequest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Arcade;
using Baffleword.Core.Random;

/// <summary>
/// A run for the Arcade game screen to play.
/// </summary>
/// <param name="Mode">A Level Run or Endless.</param>
/// <param name="WorldId">The world of a Level Run; <see langword="null"/> for Endless.</param>
/// <param name="Seed">The run's seed.</param>
/// <param name="SceneryWorldId">
/// The world whose look an Endless run wears (the furthest the player has reached); <see langword="null"/> for a Level
/// Run, which wears its own world's, or for the first world.
/// </param>
public sealed record ArcadeLaunchRequest(ArcadeMode Mode, string? WorldId, BoardSeed Seed, string? SceneryWorldId = null)
{
    /// <summary>Gets the challenge schedule, when this is a weekly or a boss run.</summary>
    public ArcadeChallenge? Challenge { get; init; }

    /// <summary>Gets the server-issued ticket for a ranked, equipment-free course.</summary>
    public Online.RankedArcadeTicket? OnlineTicket { get; init; }

    /// <summary>Starts a local challenge.</summary>
    /// <param name="challenge">The chosen course.</param>
    /// <returns>A request for its first stage.</returns>
    public static ArcadeLaunchRequest ForChallenge(ArcadeChallenge challenge)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        return new ArcadeLaunchRequest(challenge.Mode, challenge.Scenes[0].Id, challenge.Seed) { Challenge = challenge };
    }

    /// <summary>
    /// Gets a world's Level Run.
    /// </summary>
    /// <param name="worldId">The world.</param>
    /// <param name="seed">The run's seed.</param>
    /// <returns>The request.</returns>
    public static ArcadeLaunchRequest LevelRun(string worldId, BoardSeed seed) => new(ArcadeMode.LevelRun, worldId, seed);

    /// <summary>
    /// Gets an Endless run.
    /// </summary>
    /// <param name="seed">The run's seed.</param>
    /// <param name="sceneryWorldId">The world whose look the run wears, or <see langword="null"/> for the first world.</param>
    /// <returns>The request.</returns>
    public static ArcadeLaunchRequest Endless(BoardSeed seed, string? sceneryWorldId = null) => new(ArcadeMode.Endless, null, seed, sceneryWorldId);

    /// <summary>
    /// Gets the look the run wears: a Level Run its world's, Endless its scenery world's (the catalog's first world when
    /// none is named), or the menu look for a world the catalog doesn't have.
    /// </summary>
    /// <param name="catalog">The Arcade catalog.</param>
    /// <returns>The look context.</returns>
    public Looks.LookContext LookIn(ArcadeCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        string? first = catalog.Worlds.Count > 0 ? catalog.Worlds[0].Id : null;
        string? worldId = Mode == ArcadeMode.Endless ? SceneryWorldId ?? first : WorldId;
        return catalog.TryGetWorld(worldId, out ArcadeWorld? world) ? Looks.LookContext.ArcadeWorld(world.LookId) : Looks.LookContext.Menus;
    }
}
