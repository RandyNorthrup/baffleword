// <copyright file="SeasonalCalendar.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The seasons' windows on the calendar, both days included (CULTURAL_REVIEW_SEASONAL.md): Carnival from 20 January to
/// Ash Wednesday, 46 days before Easter Sunday; Marigold Night from 28 October to 2 November only. Carnival Lights can be
/// picked on any date and is the Casual default in its window; Marigold Night is offered only in its window, never as
/// an all-October skin.
/// </summary>
public static class SeasonalCalendar
{
    /// <summary>How many days Ash Wednesday comes before Easter Sunday.</summary>
    public const int AshWednesdayBeforeEaster = 46;

    private static readonly (int Month, int Day) _carnivalStart = (1, 20);
    private static readonly (int Month, int Day) _marigoldStart = (10, 28);
    private static readonly (int Month, int Day) _marigoldEnd = (11, 2);

    /// <summary>
    /// Gets Easter Sunday of a year in the Gregorian calendar, by the anonymous Gregorian computus (Meeus, Jones,
    /// Butcher).
    /// </summary>
    /// <param name="year">The year, 1583 or later.</param>
    /// <returns>Easter Sunday.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The year is before the Gregorian calendar.</exception>
    public static DateOnly EasterSunday(int year)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1583);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, DateOnly.MaxValue.Year);
        int golden = year % 19;
        int century = year / 100;
        int yearOfCentury = year % 100;
        int epact = ((19 * golden) + century - (century / 4) - ((century - ((century + 8) / 25) + 1) / 3) + 15) % 30;
        int weekday = (32 + (2 * (century % 4)) + (2 * (yearOfCentury / 4)) - epact - (yearOfCentury % 4)) % 7;
        int correction = (golden + (11 * epact) + (22 * weekday)) / 451;
        int dayOfSpring = epact + weekday - (7 * correction) + 114;
        return new DateOnly(year, dayOfSpring / 31, (dayOfSpring % 31) + 1);
    }

    /// <summary>
    /// Gets Ash Wednesday of a year: 46 days before Easter Sunday, the end of the Carnival window.
    /// </summary>
    /// <param name="year">The year, 1583 or later.</param>
    /// <returns>Ash Wednesday.</returns>
    public static DateOnly AshWednesday(int year) => EasterSunday(year).AddDays(-AshWednesdayBeforeEaster);

    /// <summary>
    /// Gets whether a date is inside a season's window, both days included.
    /// </summary>
    /// <param name="season">The season.</param>
    /// <param name="date">The player's local date.</param>
    /// <returns><see langword="true"/> from the window's first day to its last.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The season is not a defined season.</exception>
    public static bool IsInSeason(LookSeason season, DateOnly date) => season switch
    {
        LookSeason.Carnival => date >= On(date.Year, _carnivalStart) && date <= AshWednesday(date.Year),
        LookSeason.MarigoldNight => date >= On(date.Year, _marigoldStart) && date <= On(date.Year, _marigoldEnd),
        _ => throw new ArgumentOutOfRangeException(nameof(season), season, "Not a season."),
    };

    /// <summary>
    /// Gets whether a season's scape is offered on a date: Carnival Lights on any date, Marigold Night only in its
    /// window.
    /// </summary>
    /// <param name="season">The season.</param>
    /// <param name="date">The player's local date.</param>
    /// <returns><see langword="true"/> when the player may pick the scape that day.</returns>
    public static bool IsOffered(LookSeason season, DateOnly date) =>
        season == LookSeason.Carnival || IsInSeason(season, date);

    private static DateOnly On(int year, (int Month, int Day) day) => new(year, day.Month, day.Day);
}
