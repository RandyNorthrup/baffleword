// <copyright file="StubDaily.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Moq;

/// <summary>
/// A Daily service for screens whose tests are not about the Daily: today is 2026-10-20, nothing is played yet, and
/// no streak.
/// </summary>
internal static class StubDaily
{
    public static DateOnly Today { get; } = new(2026, 10, 20);

    public static IDailyService Create() => Mock(Today).Object;

    public static Mock<IDailyService> Mock(DateOnly today)
    {
        var daily = new Mock<IDailyService>();
        daily.SetupGet(d => d.Boards).Returns([GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard]);
        daily.SetupGet(d => d.Today).Returns(today);
        daily.SetupGet(d => d.TimeUntilNextDaily).Returns(TimeSpan.FromHours(4) + TimeSpan.FromMinutes(12) + TimeSpan.FromSeconds(9));
        daily.Setup(d => d.GetDayAsync(It.IsAny<DateOnly>())).ReturnsAsync((DateOnly day) => new DailyDay(day, [], DailyStreak.None));
        daily.Setup(d => d.GetTopAsync(It.IsAny<GameMode>(), It.IsAny<int>())).ReturnsAsync([]);
        daily.Setup(d => d.FlushAsync()).Returns(Task.CompletedTask);
        return daily;
    }
}
