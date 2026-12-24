// <copyright file="AchievementCatalogValidatorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The catalog rules reject bad data: duplicates, malformed Steam names, out-of-order tiers,
/// non-increasing targets, unknown counters, feature mismatches and malformed JSON.
/// </summary>
public sealed class AchievementCatalogValidatorTests
{
    private static readonly AchievementCounterDefinition _thawed = new("ice.layers-thawed", CounterKind.Total, AchievementFeature.Arcade, SteamStatName: "STAT_ICE_LAYERS_THAWED");

    [Fact]
    public void AValidTieredSet_HasNoErrors()
    {
        Validate(Tier("bronze", 1, 25), Tier("silver", 2, 100)).Should().BeEmpty();
    }

    [Fact]
    public void DuplicateKeysIdsAndSteamNames_AreReported()
    {
        AchievementDefinition first = Single("casual.a", 1);

        Validate(first, first with { BadgeSlug = "ach_other" }).Should().Contain([
            "duplicate key 'casual.a'",
            "duplicate id '1'",
            "duplicate Steam API name 'ACH_CASUAL_A'",
        ]);
    }

    [Theory]
    [InlineData("ach_casual_a")]
    [InlineData("ACH-CASUAL-A")]
    [InlineData("")]
    public void SteamApiNames_OutsideTheSteamworksFormat_AreReported(string steamName)
    {
        Validate(Single("casual.a", 1) with { SteamApiName = steamName })
            .Should().ContainSingle(e => e.Contains("Steam API name", StringComparison.Ordinal));
    }

    [Fact]
    public void SteamApiNames_LongerThan64Characters_AreReported()
    {
        string key = "casual." + new string('a', 70);

        Validate(Single(key, 1)).Should().ContainSingle(e => e.Contains("must be 1-64 characters", StringComparison.Ordinal));
    }

    [Fact]
    public void SteamApiNames_ThatDoNotFollowTheKey_AreReported()
    {
        Validate(Single("casual.a", 1) with { SteamApiName = "ACH_CASUAL_B" })
            .Should().ContainSingle(e => e.Contains("must be ACH_CASUAL_A", StringComparison.Ordinal));
    }

    [Fact]
    public void TiersOutOfOrder_AreReported()
    {
        Validate(Tier("silver", 1, 25), Tier("bronze", 2, 100))
            .Should().Contain(e => e.Contains("tier 1 is Silver, expected Bronze", StringComparison.Ordinal));
    }

    [Fact]
    public void TierTargetsThatDoNotIncrease_AreReported()
    {
        Validate(Tier("bronze", 1, 100), Tier("silver", 2, 100))
            .Should().ContainSingle(e => e.Contains("Silver target 100 must be above Bronze target 100", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownCountersAndFeatureMismatches_AreReported()
    {
        Validate(Single("casual.a", 1) with { Counter = "nope" })
            .Should().Contain("achievement 'casual.a': unknown counter 'nope'");
        Validate(Single("casual.a", 1) with { RequiredFeature = AchievementFeature.Daily })
            .Should().Contain(e => e.Contains("needs Daily but its counter 'ice.layers-thawed' is fed by Arcade", StringComparison.Ordinal));
    }

    [Fact]
    public void SecretOutsideTheSecretCategory_IsReported()
    {
        Validate(Single("casual.a", 1) with { IsSecret = true })
            .Should().ContainSingle(e => e.Contains("Secret category", StringComparison.Ordinal));
    }

    [Fact]
    public void ARoundAchievement_WithACounterToo_IsReported()
    {
        Validate(Single("casual.a", 1) with { Round = new RoundCondition(RoundCheck.Score, 100) })
            .Should().ContainSingle(e => e.Contains("exactly one condition", StringComparison.Ordinal));
    }

    [Fact]
    public void AProgressCounterWithoutASteamStat_IsReported()
    {
        AchievementCounterDefinition noStat = _thawed with { SteamStatName = null };

        AchievementCatalogValidator.Validate([Single("casual.a", 1) with { Target = 10 }], [noStat])
            .Should().ContainSingle(e => e.Contains("needs a Steam stat (STAT_ICE_LAYERS_THAWED)", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAchievementsOwnMistakes_AreEachReported()
    {
        AchievementDefinition broken = Single("casual.a", 1) with { Key = "Casual A", Id = 0, Name = " ", BadgeSlug = "medal", TierGroup = "casual", Target = 0 };

        Validate(broken).Should().Contain([
            "achievement 'Casual A': the key must be lower-case words joined by '.' or '-'",
            "achievement 'Casual A': the id must be 1 or more",
            "achievement 'Casual A': needs a name and a description",
            "achievement 'Casual A': badge 'medal' must be an 'ach_' slug",
            "achievement 'Casual A': a tier needs a tier group and a tier group needs a tier",
            "achievement 'Casual A': the target must be 1 or more",
        ]);
    }

    [Fact]
    public void ARoundChecksMistakes_AreEachReported()
    {
        AchievementDefinition round = Single("casual.a", 1) with { Counter = null };

        Validate(round with { Round = new RoundCondition((RoundCheck)999, 1) }).Should().Contain("achievement 'casual.a': round check 999 has no predicate");
        Validate(round with { Round = new RoundCondition(RoundCheck.Score, -1) }).Should().Contain(e => e.Contains("must not be negative", StringComparison.Ordinal));
        Validate(round with { Round = new RoundCondition(RoundCheck.ValidWordsWithin, 5) }).Should().Contain(e => e.Contains("a time window needs seconds", StringComparison.Ordinal));
        Validate(round with { Round = new RoundCondition(RoundCheck.Score, 100), Target = 3 }).Should().Contain("achievement 'casual.a': a round achievement has a target of 1");
    }

    [Fact]
    public void ACountersMistakes_AreEachReported()
    {
        AchievementCounterDefinition broken = _thawed with { Id = "Ice Layers", Statistic = CounterStatistic.RoundsPlayed };

        AchievementCatalogValidator.Validate([], [broken, broken]).Should().Contain([
            "counter 'Ice Layers': the ID must be lower-case words joined by '.' or '-'",
            "counter 'Ice Layers': duplicate counter ID",
            "counter 'Ice Layers': a statistic counter, and only one, names the statistic it mirrors",
            "counter 'Ice Layers': no achievement uses it",
        ]).And.Contain(e => e.Contains("Steam stat 'STAT_ICE_LAYERS_THAWED' must be", StringComparison.Ordinal));
    }

    [Fact]
    public void TiersThatDontShareOneCounter_AreReported()
    {
        Validate(Tier("bronze", 1, 25), Tier("silver", 2, 100) with { Counter = null, Round = new RoundCondition(RoundCheck.Score, 100), Target = 1 })
            .Should().Contain(e => e.Contains("every tier must share one counter", StringComparison.Ordinal))
            .And.Contain(e => e.Contains("tiers unlock on a counter, not a round check", StringComparison.Ordinal));
    }

    [Fact]
    public void Constructor_RejectsAnInvalidCatalog_ListingTheProblem()
    {
        Action act = () => _ = new AchievementCatalog([Tier("silver", 1, 25)], [_thawed]);

        act.Should().Throw<InvalidDataException>().WithMessage("*tier 1 is Silver, expected Bronze*");
    }

    [Theory]
    [InlineData("""{"achievements": [{"id": 1, "key": "a.b", "tier": "diamond"}]}""", "*unknown tier 'diamond'*")]
    [InlineData("""{"achievements": [{"id": 1, "key": "a.b", "feature": "Arcade1"}]}""", "*unknown feature 'Arcade1'*")]
    [InlineData("""{"achievements": [{"id": 1, "key": "a.b", "tagret": 5}]}""", "*not valid JSON*")]
    [InlineData("""{"achievements": [""", "*not valid JSON*")]
    public void Parse_RejectsBadJson_WithAReadableMessage(string json, string message)
    {
        Action act = () => AchievementCatalog.Parse(json);

        act.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    [Fact]
    public void Parse_ReadsAMinimalCatalog()
    {
        const string CatalogJson = """
            {
              "schemaVersion": 1,
              "counters": [{"id": "core.rounds-played", "kind": "statistic", "feature": "tournament", "statistic": "roundsPlayed"}],
              "achievements": [
                {"id": 1, "key": "core.first-words", "steamApiName": "ACH_CORE_FIRST_WORDS", "name": "First Words",
                 "description": "Complete your first round", "category": "milestones", "feature": "tournament",
                 "badge": "ach_01", "counter": "core.rounds-played"},
                {"id": 6, "key": "core.long-word", "steamApiName": "ACH_CORE_LONG_WORD", "name": "Long Word",
                 "description": "Find a word with 7+ letters", "category": "wordHunting", "feature": "tournament",
                 "badge": "ach_06", "round": {"check": "wordLength", "minimum": 7, "board": "bigBoard"}}
              ]
            }
            """;

        AchievementCatalog catalog = AchievementCatalog.Parse(CatalogJson);

        catalog.FindByKey("core.first-words")!.Target.Should().Be(1);
        catalog.FindById(6)!.Round.Should().Be(new RoundCondition(RoundCheck.WordLength, 7, 0, GameMode.BigBoard));
        catalog.FindCounter("core.rounds-played")!.Statistic.Should().Be(CounterStatistic.RoundsPlayed);
    }

    private static List<string> Validate(params AchievementDefinition[] achievements) =>
        [.. AchievementCatalogValidator.Validate(achievements, [_thawed])];

    private static AchievementDefinition Single(string key, int id) => new()
    {
        Id = id,
        Key = key,
        SteamApiName = AchievementCatalogValidator.SteamApiNameFor(key),
        Name = "Name",
        Description = "Description",
        Category = AchievementCategory.Mechanics,
        RequiredFeature = AchievementFeature.Arcade,
        BadgeSlug = "ach_" + key,
        Counter = _thawed.Id,
    };

    private static AchievementDefinition Tier(string tier, int id, long target) =>
        Single("ice.icebreaker." + tier, id) with
        {
            Tier = Enum.Parse<AchievementTier>(tier, ignoreCase: true),
            TierGroup = "ice.icebreaker",
            Target = target,
        };
}
