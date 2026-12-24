// <copyright file="IIntroCardStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Remembers which intro cards the player has seen, so each shows once, across restarts.
/// </summary>
public interface IIntroCardStore
{
    /// <summary>
    /// Reads the cards seen.
    /// </summary>
    /// <returns>Their ids.</returns>
    Task<IReadOnlySet<string>> LoadSeenAsync();

    /// <summary>Reads all discovered journal pages, including cards the player wants to see again.</summary>
    /// <returns>Discovered mechanic ids.</returns>
    Task<IReadOnlySet<string>> LoadDiscoveriesAsync() => LoadSeenAsync();

    /// <summary>
    /// Remembers a card as seen.
    /// </summary>
    /// <param name="cardId">The card's id.</param>
    /// <param name="seenAtUtc">When it was seen.</param>
    /// <returns>A task that completes once it is saved.</returns>
    Task MarkSeenAsync(string cardId, DateTime seenAtUtc);

    /// <summary>
    /// Forgets every card seen, so each shows again (Settings, "Show intro cards again").
    /// </summary>
    /// <returns>A task that completes once they are forgotten.</returns>
    Task ResetAsync();
}
