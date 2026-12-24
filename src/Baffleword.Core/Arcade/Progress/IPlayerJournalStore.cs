// <copyright file="IPlayerJournalStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Persistent player experience, daily quests and first-hand weather discoveries.</summary>
public interface IPlayerJournalStore
{
    /// <summary>Raised after a new board contributes experience.</summary>
    event EventHandler? Changed;

    /// <summary>Credits one completed board once.</summary>
    /// <param name="activity">Its actual results.</param>
    /// <returns>The write.</returns>
    Task RecordAsync(PlayerActivity activity);

    /// <summary>Reads XP and the day's three quests.</summary>
    /// <param name="day">Local date.</param>
    /// <returns>The journal.</returns>
    Task<PlayerJournal> ReadAsync(DateOnly day);

    /// <summary>Claims a completed quest and credits the bank atomically.</summary>
    /// <param name="day">Date shown by the journal.</param>
    /// <param name="questId">Selected quest.</param>
    /// <returns>The reward description, or null if it was unavailable.</returns>
    Task<string?> ClaimAsync(DateOnly day, string questId);

    /// <summary>Records a weather event when it starts on the board.</summary>
    /// <param name="weather">Witnessed event.</param>
    /// <returns>The number of different kinds witnessed.</returns>
    Task<int> WitnessWeatherAsync(WeatherKind weather);
}
