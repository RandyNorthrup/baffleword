// <copyright file="AchievementCatalogTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using System.Text.RegularExpressions;
using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Xunit;

/// <summary>
/// The shipped catalog: complete against docs/achievements.md, and every entry valid (unique keys
/// and Steam names in the Steamworks format, tiers in order with increasing targets).
/// </summary>
public sealed partial class AchievementCatalogTests
{
    private static readonly AchievementCatalog _catalog = AchievementCatalog.Default;

    [Fact]
    public void ShippedCatalog_Has26LegacyAnd187NewEntries_For152Achievements()
    {
        _catalog.Achievements.Should().HaveCount(213);
        _catalog.Achievements.Count(a => a.Id is >= 1 and <= 26).Should().Be(26);
        _catalog.Achievements.Count(a => a.Id > 26).Should().Be(187, "one entry per new badge image, each tier on its own");
        _catalog.Achievements.Select(a => a.TierGroup ?? a.Key).Distinct().Should().HaveCount(152);
    }

    [Fact]
    public void ShippedCatalog_PassesEveryCatalogRule()
    {
        AchievementCatalogValidator.Validate(_catalog.Achievements, _catalog.Counters).Should().BeEmpty();
    }

    [Fact]
    public void KeysIdsSteamNamesAndBadges_AreUnique()
    {
        _catalog.Achievements.Select(a => a.Key).Should().OnlyHaveUniqueItems();
        _catalog.Achievements.Select(a => a.Id).Should().OnlyHaveUniqueItems();
        _catalog.Achievements.Select(a => a.SteamApiName).Should().OnlyHaveUniqueItems();
        _catalog.Achievements.Select(a => a.BadgeSlug).Should().OnlyHaveUniqueItems();
        _catalog.Counters.Select(c => c.Id).Should().OnlyHaveUniqueItems();
        _catalog.Counters.Select(c => c.SteamStatName).OfType<string>().Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void SteamApiNames_MeetTheSteamworksFormat()
    {
        _catalog.Achievements.Should().OnlyContain(a => SteamName().IsMatch(a.SteamApiName) && a.SteamApiName.Length <= 64);
        _catalog.Achievements.Should().OnlyContain(a => a.SteamApiName == "ACH_" + a.Key.ToUpperInvariant().Replace('.', '_').Replace('-', '_'));
        _catalog.Counters.Select(c => c.SteamStatName).OfType<string>().Should().OnlyContain(s => SteamName().IsMatch(s) && s.Length <= 64);
    }

    [Fact]
    public void TieredSets_RunBronzeToPlatinum_WithStrictlyIncreasingTargets()
    {
        List<IGrouping<string, AchievementDefinition>> groups = [.. _catalog.Achievements.Where(a => a.TierGroup is not null).GroupBy(a => a.TierGroup!)];

        groups.Should().HaveCount(25);
        foreach (IGrouping<string, AchievementDefinition> group in groups)
        {
            List<AchievementDefinition> tiers = [.. group];
            tiers.Select(t => t.Tier).Should().Equal(Enumerable.Range(1, tiers.Count).Select(i => (AchievementTier)i), group.Key);
            tiers.Select(t => t.Target).Should().BeInAscendingOrder(group.Key).And.OnlyHaveUniqueItems(group.Key);
            tiers.Select(t => t.Counter).Distinct().Should().ContainSingle(group.Key);
            tiers.Should().OnlyContain(t => t.Key == group.Key + "." + TierWord(t.Tier));
            tiers.Should().OnlyContain(t => t.BadgeSlug == $"ach_{group.Key}_{TierWord(t.Tier)[0]}");
        }
    }

    [Fact]
    public void TheClassicTheM3TheM4AndTheM5Achievements_AreAvailableToday()
    {
        // M3 ships Casual, Custom and rotation: their seven achievements join the classic 26. M4 ships the Daily and board
        // codes: Daily Bread, the four On a Roll tiers, Daily Devotion, Sharing Is Caring and the secret Night Owl. M5
        // ships Numbers and Cipher: By the Numbers, Number Cruncher, Codebreaker and Enigma.
        List<string> expected =
        [
            .. _catalog.Achievements.Where(a => a.Id <= 26).Select(a => a.Key),
            "casual.take-your-time",
            "casual.full-sweep",
            "casual.unassisted",
            "custom.architect",
            "custom.long-haul",
            "custom.purist",
            "daily.first",
            "daily.streak.bronze",
            "daily.streak.silver",
            "daily.streak.gold",
            "daily.streak.platinum",
            "daily.half-board",
            "seeded.shared",
            "numbers.first",
            "numbers.cruncher",
            "cipher.codebreaker",
            "cipher.enigma",
            "board.fresh-perspective",
            "secret.night-owl",
        ];

        _catalog.Achievements.Where(a => a.IsAvailable(FeatureAvailability.Shipped) && a.RequiredFeature <= AchievementFeature.Cipher)
            .Select(a => a.Key).Should().Equal(expected);
        FeatureAvailability.ShippedFeatures.Should().BeEquivalentTo(Enum.GetValues<AchievementFeature>(), "the full first-release catalog is playable");
    }

    [Fact]
    public void SecretAchievements_AreTheSixInTheSecretCategory()
    {
        _catalog.Achievements.Where(a => a.IsSecret).Select(a => a.Key).Should().BeEquivalentTo(
            "secret.nine-lives", "secret.pacifist", "secret.night-owl", "secret.dragon-word", "secret.slowpoke", "secret.couch-potato");
        _catalog.Achievements.Where(a => a.IsSecret).Should().OnlyContain(a => a.Category == AchievementCategory.Secret);
    }

    [Fact]
    public void EveryCounter_IsUsed_AndEveryProgressCounterHasASteamStat()
    {
        _catalog.Counters.Should().OnlyContain(c => _catalog.Achievements.Any(a => a.Counter == c.Id));
        _catalog.Achievements.Where(a => a.ShowsProgress)
            .Should().OnlyContain(a => _catalog.FindCounter(a.Counter)!.SteamStatName != null);
    }

    [Fact]
    public void Catalog_MatchesTheDesignDocument_IdsNamesAndTierCounts()
    {
        Dictionary<string, (string Name, int Tiers)> documented = ReadDesignCatalog();
        Dictionary<string, List<AchievementDefinition>> shipped = _catalog.Achievements
            .Where(a => a.Id > 26)
            .GroupBy(a => a.TierGroup ?? a.Key)
            .ToDictionary(g => g.Key, g => g.ToList());

        documented.Should().HaveCount(126);
        shipped.Keys.Should().BeEquivalentTo(documented.Keys);
        foreach ((string id, (string name, int tiers)) in documented)
        {
            List<AchievementDefinition> entries = shipped[id];
            entries.Should().HaveCount(tiers, id);
            if (tiers == 1)
            {
                entries[0].Name.Should().Be(name, id);
            }
            else
            {
                string[] names = name.Split(" / ");
                entries.Select(e => e.Name).Should().Equal(
                    names.Length == tiers ? names : entries.Select(e => $"{name} ({e.Tier})"), id);
            }
        }
    }

    private static string TierWord(AchievementTier tier) => tier switch
    {
        AchievementTier.Bronze => "bronze",
        AchievementTier.Silver => "silver",
        AchievementTier.Gold => "gold",
        AchievementTier.Platinum => "platinum",
        _ => "none",
    };

    private static Dictionary<string, (string Name, int Tiers)> ReadDesignCatalog()
    {
        string path = Path.Combine(AchievementTestData.RepositoryRoot, "docs", "achievements.md");
        Dictionary<string, (string, int)> entries = new(StringComparer.Ordinal);
        foreach (string line in File.ReadLines(path).Where(l => l.StartsWith('|')))
        {
            string[] cells = [.. line.Split('|').Select(c => c.Trim())];
            if (cells.Length > 3 && CatalogId().IsMatch(cells[1]))
            {
                // | ID | Name | Unlock condition | Tier | ...: the tier column lists B/S/G/P letters.
                string tier = cells.Length > 4 ? cells[4] : "—";
                entries[cells[1]] = (cells[2], tier.Contains('/', StringComparison.Ordinal) ? tier.Split('/').Length : 1);
            }

            foreach (Match world in WorldCell().Matches(line))
            {
                entries[world.Groups["id"].Value] = (world.Groups["name"].Value.Trim(), 1);
            }
        }

        return entries;
    }

    [GeneratedRegex("^[A-Z0-9_]+$")]
    private static partial Regex SteamName();

    [GeneratedRegex("^[a-z]+\\.[a-z-]+$")]
    private static partial Regex CatalogId();

    [GeneratedRegex("(?<id>[a-z]+\\.(?:boss|boss-pure|mastery)): (?<name>[^|]+)")]
    private static partial Regex WorldCell();
}
