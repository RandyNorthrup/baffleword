// <copyright file="TestZones.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

/// <summary>
/// Time zones built in code, so date and clock-change tests behave the same on every machine.
/// </summary>
internal static class TestZones
{
    /// <summary>
    /// Gets a US-style zone: UTC-5, with daylight time (UTC-4) from 02:00 on the second Sunday of March to 02:00 on the
    /// first Sunday of November. In 2026 the clocks go forward on March 8 and back on November 1.
    /// </summary>
    public static TimeZoneInfo Eastern { get; } = TimeZoneInfo.CreateCustomTimeZone(
        "Test Eastern",
        TimeSpan.FromHours(-5),
        "Test Eastern",
        "Test Eastern Standard",
        "Test Eastern Daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Unspecified), 3, 2, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Unspecified), 11, 1, DayOfWeek.Sunday)),
        ]);

    /// <summary>
    /// Gets a zone whose clock changes touch midnight: UTC-4, with daylight time (UTC-3) from 00:00 on the first Sunday
    /// of September (midnight is skipped: 23:59:59 is followed by 01:00) to 01:00 daylight time on the first Sunday of
    /// April (the clock goes back to 00:00, so the hour after midnight repeats). Midnight is skipped on September 6, 2026
    /// and repeated on April 4, 2027.
    /// </summary>
    public static TimeZoneInfo MidnightChange { get; } = TimeZoneInfo.CreateCustomTimeZone(
        "Test Midnight",
        TimeSpan.FromHours(-4),
        "Test Midnight",
        "Test Midnight Standard",
        "Test Midnight Daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), 9, 1, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 1, 0, 0, DateTimeKind.Unspecified), 4, 1, DayOfWeek.Sunday)),
        ]);

    /// <summary>
    /// Gets a fixed zone at the given offset from UTC.
    /// </summary>
    /// <param name="hours">The offset in hours.</param>
    /// <returns>The zone.</returns>
    public static TimeZoneInfo Fixed(int hours) => TimeZoneInfo.CreateCustomTimeZone(
        $"Test UTC{hours:+0;-0}",
        TimeSpan.FromHours(hours),
        $"Test UTC{hours:+0;-0}",
        $"Test UTC{hours:+0;-0}");
}
