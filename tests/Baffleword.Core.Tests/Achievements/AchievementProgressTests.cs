// <copyright file="AchievementProgressTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Xunit;

/// <summary>
/// Progress on counter achievements is computable for display ("37/50").
/// </summary>
public sealed class AchievementProgressTests
{
    [Theory]
    [InlineData(37, 50, "37/50")]
    [InlineData(0, 10, "0/10")]
    [InlineData(64, 50, "50/50")]
    [InlineData(-3, 50, "0/50")]
    [InlineData(812, 1000, "812/1,000")]
    public void ToDisplayText_ShowsCurrentOverTarget_CappedAtTheTarget(long current, long target, string expected)
    {
        new AchievementProgress(current, target).ToDisplayText(CultureInfo.InvariantCulture).Should().Be(expected);
    }

    [Fact]
    public void None_HasNoProgressBarAndNoText()
    {
        AchievementProgress.None.HasProgress.Should().BeFalse();
        AchievementProgress.None.ToDisplayText(CultureInfo.InvariantCulture).Should().BeEmpty();
        new AchievementProgress(0, 1).HasProgress.Should().BeFalse("a one-shot shows no bar");
        new AchievementProgress(25, 100).Fraction.Should().Be(0.25);
    }

    [Fact]
    public void GetProgress_FollowsTheRoundsPlayedCounter()
    {
        AchievementService sut = AchievementTestData.Service();
        sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 37, TotalWordsFound = 812 });

        Progress(sut, "core.dedicated").Should().Be(new AchievementProgress(37, 10));
        Progress(sut, "core.veteran").ToDisplayText(CultureInfo.InvariantCulture).Should().Be("37/50");
        Progress(sut, "core.marathon").ToDisplayText(CultureInfo.InvariantCulture).Should().Be("37/100");
        Progress(sut, "core.word-scholar").ToDisplayText(CultureInfo.InvariantCulture).Should().Be("812/1,000");
    }

    [Theory]
    [InlineData("core.first-words")]
    [InlineData("core.word-hoarder")]
    [InlineData("core.high-roller")]
    public void GetProgress_IsNone_ForOneShotsAndRoundAchievements(string key)
    {
        AchievementService sut = AchievementTestData.Service();

        Progress(sut, key).Should().Be(AchievementProgress.None);
    }

    [Fact]
    public void GetProgress_ResolvesAnAchievementReadFromStorageById()
    {
        AchievementService sut = AchievementTestData.Service();
        sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 12 });

        sut.GetProgress(new Achievement { Id = 12 }).Should().Be(new AchievementProgress(12, 50));
    }

    private static AchievementProgress Progress(AchievementService sut, string key) =>
        sut.GetProgress(sut.GetAllAchievements().Single(a => a.Key == key));
}
