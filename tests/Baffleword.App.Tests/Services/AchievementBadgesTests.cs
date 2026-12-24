// <copyright file="AchievementBadgesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// Badge art comes from each catalog definition's slug (the original 26 keep their
/// numbered art), locked achievements use the locked badge, hidden secrets use the shared secret badge,
/// every catalog entry has its art, and no shipped badge is orphaned.
/// </summary>
public sealed class AchievementBadgesTests
{
    private static readonly AchievementCatalog _catalog = AchievementCatalog.Default;

    private static string BadgeFolder => Path.Combine(RepositoryRoot(), "src", "Baffleword.App", "Assets", "Achievements");

    [Theory]
    [InlineData(1, "avares://Baffleword/Assets/Achievements/ach_01.png")]
    [InlineData(9, "avares://Baffleword/Assets/Achievements/ach_09.png")]
    [InlineData(26, "avares://Baffleword/Assets/Achievements/ach_26.png")]
    public void GetBadgeUri_KeepsTheNumberedArtOfTheOriginalAchievements(int id, string expected)
    {
        AchievementBadges.GetBadgeUri(id).Should().Be(new Uri(expected));
        AchievementBadges.GetBadgeUri(_catalog.FindById(id)!).Should().Be(new Uri(expected));
    }

    [Theory]
    [InlineData("ice.icebreaker.gold", "ach_ice.icebreaker_g.png")]
    [InlineData("daily.streak.platinum", "ach_daily.streak_p.png")]
    [InlineData("casual.take-your-time", "ach_casual.take-your-time.png")]
    [InlineData("secret.night-owl", "ach_secret.night-owl.png")]
    public void GetBadgeUri_UsesTheCatalogSlug_WithTheTierSuffix(string key, string file)
    {
        AchievementBadges.GetBadgeUri(_catalog.FindByKey(key)!).Should().Be(new Uri(AchievementBadges.AssetFolder + file));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void GetBadgeUri_RejectsIdsBelowOne(int id)
    {
        Action act = () => AchievementBadges.GetBadgeUri(id);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void GetDisplayBadgeUri_LockedAchievement_ShowsTheLockedBadge()
    {
        var achievement = new Achievement { Id = 7, IsUnlocked = false };

        AchievementBadges.GetDisplayBadgeUri(achievement).Should().Be(AchievementBadges.LockedBadgeUri);
        AchievementBadges.LockedBadgeUri.Should().Be(new Uri("avares://Baffleword/Assets/Achievements/badge_locked.png"));
    }

    [Fact]
    public void GetDisplayBadgeUri_UnlockedAchievement_ShowsItsOwnArt()
    {
        var achievement = new Achievement { Id = 7, IsUnlocked = true };

        AchievementBadges.GetDisplayBadgeUri(achievement).Should().Be(AchievementBadges.GetBadgeUri(7));
    }

    [Fact]
    public void GetDisplayBadgeUri_IgnoringLockState_ShowsItsOwnArt()
    {
        var achievement = new Achievement { Id = 12, IsUnlocked = false };

        AchievementBadges.GetDisplayBadgeUri(achievement, ignoreLockState: true).Should().Be(AchievementBadges.GetBadgeUri(12));
    }

    [Fact]
    public void GetDisplayBadgeUri_AchievementWithoutAValidId_ShowsTheLockedBadge()
    {
        AchievementBadges.GetDisplayBadgeUri(new Achievement { Id = 0, IsUnlocked = true }).Should().Be(AchievementBadges.LockedBadgeUri);
    }

    [Fact]
    public void GetDisplayBadgeUri_TieredAchievement_ShowsItsTierFrameOnceUnlocked()
    {
        AchievementDefinition silver = _catalog.FindByKey("bombs.squad.silver")!;

        AchievementBadges.GetDisplayBadgeUri(new Achievement { Id = silver.Id, Definition = silver, IsUnlocked = true })
            .Should().Be(new Uri(AchievementBadges.AssetFolder + "ach_bombs.squad_s.png"));
        AchievementBadges.GetDisplayBadgeUri(new Achievement { Id = silver.Id, Definition = silver })
            .Should().Be(AchievementBadges.LockedBadgeUri);
    }

    [Fact]
    public void GetDisplayBadgeUri_SecretAchievement_ShowsTheSharedSecretBadgeUntilUnlocked()
    {
        AchievementDefinition secret = _catalog.FindByKey("secret.pacifist")!;

        AchievementBadges.GetDisplayBadgeUri(new Achievement { Id = secret.Id, Definition = secret })
            .Should().Be(AchievementBadges.SecretLockedBadgeUri);
        AchievementBadges.SecretLockedBadgeUri.Should().Be(new Uri("avares://Baffleword/Assets/Achievements/ach_secret-locked.png"));
        AchievementBadges.GetDisplayBadgeUri(new Achievement { Id = secret.Id, Definition = secret, IsUnlocked = true })
            .Should().Be(new Uri(AchievementBadges.AssetFolder + "ach_secret.pacifist.png"));
    }

    [Fact]
    public void EveryCatalogEntry_HasAnExistingBadgeFile()
    {
        List<string> missing = [
            .. _catalog.Achievements
                .Where(a => !File.Exists(Path.Combine(BadgeFolder, AchievementBadges.GetBadgeFileName(a))))
                .Select(a => $"{a.Key} -> {AchievementBadges.GetBadgeFileName(a)}")
        ];

        missing.Should().BeEmpty();
        File.Exists(Path.Combine(BadgeFolder, AchievementBadges.LockedBadgeFile)).Should().BeTrue();
        File.Exists(Path.Combine(BadgeFolder, AchievementBadges.SecretLockedBadgeFile)).Should().BeTrue();
    }

    [Fact]
    public void NoShippedBadge_IsOrphaned()
    {
        HashSet<string> used =
        [
            .. _catalog.Achievements.Select(AchievementBadges.GetBadgeFileName),
            .. _catalog.ReservedBadges.Select(slug => slug + ".png"),
            AchievementBadges.LockedBadgeFile,
            AchievementBadges.SecretLockedBadgeFile,
        ];

        List<string> shipped = [.. Directory.GetFiles(BadgeFolder, "*.png").Select(Path.GetFileName).OfType<string>()];

        shipped.Should().HaveCount(215, "the catalog badges, the original alternate and the locked badge");
        shipped.Where(file => !used.Contains(file)).Should().BeEmpty("every badge is mapped to an achievement or explicitly reserved");
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
    }
}
