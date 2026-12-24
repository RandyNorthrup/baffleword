// <copyright file="SeasonalCalendarTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// The seasons' windows on the local date, both days included: Carnival from 20 January to Ash Wednesday,
/// 46 days before Easter Sunday (checked against published Easter and Ash Wednesday dates across several years, the
/// latest possible Easter included), and Marigold Night from 28 October to 2 November only. Carnival Lights is offered on
/// any date, Marigold Night only in its window.
/// </summary>
public sealed class SeasonalCalendarTests
{
    [Theory]
    [InlineData(2000, 4, 23)]
    [InlineData(2008, 3, 23)]
    [InlineData(2011, 4, 24)]
    [InlineData(2016, 3, 27)]
    [InlineData(2019, 4, 21)]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2028, 4, 16)]
    [InlineData(2029, 4, 1)]
    [InlineData(2030, 4, 21)]
    [InlineData(2038, 4, 25)]
    public void EasterSunday_IsThePublishedDate(int year, int month, int day)
    {
        DateOnly easter = SeasonalCalendar.EasterSunday(year);

        easter.Should().Be(new DateOnly(year, month, day));
        easter.DayOfWeek.Should().Be(DayOfWeek.Sunday);
    }

    [Theory]
    [InlineData(2000, 3, 8)]
    [InlineData(2008, 2, 6)]
    [InlineData(2024, 2, 14)]
    [InlineData(2025, 3, 5)]
    [InlineData(2026, 2, 18)]
    [InlineData(2027, 2, 10)]
    [InlineData(2028, 3, 1)]
    [InlineData(2038, 3, 10)]
    public void AshWednesday_IsThePublishedDate_46DaysBeforeEaster(int year, int month, int day)
    {
        DateOnly ash = SeasonalCalendar.AshWednesday(year);

        ash.Should().Be(new DateOnly(year, month, day));
        ash.DayOfWeek.Should().Be(DayOfWeek.Wednesday);
        SeasonalCalendar.EasterSunday(year).DayNumber.Should().Be(ash.DayNumber + 46);
    }

    [Theory]
    [InlineData(2008)]
    [InlineData(2024)]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    [InlineData(2038)]
    public void Carnival_RunsFrom20January_ToAshWednesday_BothDaysIncluded(int year)
    {
        DateOnly ash = SeasonalCalendar.AshWednesday(year);

        SeasonalCalendar.IsInSeason(LookSeason.Carnival, new DateOnly(year, 1, 19)).Should().BeFalse("the window opens on 20 January");
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, new DateOnly(year, 1, 20)).Should().BeTrue("the first day is in the window");
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, ash.AddDays(-1)).Should().BeTrue();
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, ash).Should().BeTrue("Ash Wednesday is the last day");
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, ash.AddDays(1)).Should().BeFalse("the window closes after Ash Wednesday");
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, new DateOnly(year, 7, 1)).Should().BeFalse();
        SeasonalCalendar.IsInSeason(LookSeason.Carnival, new DateOnly(year, 12, 31)).Should().BeFalse();
    }

    [Theory]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    public void MarigoldNight_RunsFrom28October_To2November_BothDaysIncluded_AndNeverAllOctober(int year)
    {
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 10, 27)).Should().BeFalse("the window opens on 28 October");
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 10, 28)).Should().BeTrue("the first day is in the window");
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 10, 31)).Should().BeTrue();
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 11, 2)).Should().BeTrue("2 November is the last day");
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 11, 3)).Should().BeFalse("the window closes after 2 November");
        SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, new DateOnly(year, 10, 1)).Should().BeFalse("it is never an all-October skin");
        DaysOfTheYear(year).Count(day => SeasonalCalendar.IsInSeason(LookSeason.MarigoldNight, day)).Should().Be(6);
    }

    [Fact]
    public void CarnivalLights_IsOfferedOnAnyDate_AndMarigoldNight_OnlyInItsWindow()
    {
        List<DateOnly> year = DaysOfTheYear(2026);

        year.Should().OnlyContain(day => SeasonalCalendar.IsOffered(LookSeason.Carnival, day), "Carnival Lights can be picked at any time");
        year.Where(day => SeasonalCalendar.IsOffered(LookSeason.MarigoldNight, day)).Should().Equal(
            new DateOnly(2026, 10, 28), new DateOnly(2026, 10, 29), new DateOnly(2026, 10, 30), new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 2));
    }

    [Fact]
    public void AYearBeforeTheGregorianCalendar_IsRefused()
    {
        Action act = () => SeasonalCalendar.EasterSunday(1582);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static List<DateOnly> DaysOfTheYear(int year)
    {
        var first = new DateOnly(year, 1, 1);
        return [.. Enumerable.Range(0, DateTime.IsLeapYear(year) ? 366 : 365).Select(first.AddDays)];
    }
}
