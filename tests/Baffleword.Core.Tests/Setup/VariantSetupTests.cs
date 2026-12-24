// <copyright file="VariantSetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The display variants: Numbers and Cipher play under the style's own rules, rank in tables of their own, appear only
/// in Tournament and Custom, and never together.
/// </summary>
public sealed class VariantSetupTests
{
    private static readonly BoardSeed _seed = new(0xC0FFEEUL);

    [Theory]
    [InlineData(GameMode.Standard, GameVariants.Numbers)]
    [InlineData(GameMode.BigBoard, GameVariants.Cipher)]
    [InlineData(GameMode.SuperBoard, GameVariants.Numbers)]
    [InlineData(GameMode.SuperBoard, GameVariants.Cipher)]
    public void AVariantCard_PlaysTheOfficialTournamentRules_RankedInAVariantTable(GameMode board, GameVariants variant)
    {
        GameSetup plain = GameSetup.Tournament(board);

        GameSetup setup = GameSetup.Tournament(board, variant);

        setup.Style.Should().Be(PlayStyle.Tournament);
        setup.TimerDuration.Should().Be(plain.TimerDuration, "the variants never change the timer");
        setup.MinimumWordLength.Should().Be(plain.MinimumWordLength);
        setup.HintsEnabled.Should().BeFalse();
        setup.BoardSeed.Should().BeNull("a variant card plays a fresh board");
        setup.IsRanked.Should().BeTrue();
        setup.DisplayVariant.Should().Be(variant);
        setup.VariantsKey.Should().Be(variant.ToString());
        HighScoreTable.For(setup).Should().Be(HighScoreTable.Tournament(board, variant));
        HighScoreTable.For(setup).Should().NotBe(HighScoreTable.Tournament(board), "a variant round never ranks in the plain table");
    }

    [Fact]
    public void EveryVariantTable_IsItsOwn_OnEveryBoard()
    {
        foreach (GameMode board in Enum.GetValues<GameMode>())
        {
            HighScoreTable[] tables =
            [
                HighScoreTable.Tournament(board),
                HighScoreTable.Tournament(board, GameVariants.Numbers),
                HighScoreTable.Tournament(board, GameVariants.Cipher),
                HighScoreTable.Seeded(board),
                HighScoreTable.Seeded(board, GameVariants.Numbers),
                HighScoreTable.Seeded(board, GameVariants.Cipher),
            ];

            tables.Should().OnlyHaveUniqueItems();
            tables.Select(table => table.VariantsKey).Should().Equal(string.Empty, "Numbers", "Cipher", "Seeded", "Numbers,Seeded", "Cipher,Seeded");
            HighScoreTable.Tournament(board, GameVariants.None).Should().Be(HighScoreTable.Tournament(board));
            HighScoreTable.Seeded(board, GameVariants.None).Should().Be(HighScoreTable.Seeded(board));
        }
    }

    [Fact]
    public void AVariantBoardCode_PlaysTheSeededVariant_InItsOwnSeededTable()
    {
        GameSetup setup = GameSetup.Tournament(GameMode.BigBoard, _seed, GameVariants.Cipher);

        setup.Variants.Should().Be(GameVariants.Cipher | GameVariants.Seeded);
        setup.IsSeeded.Should().BeTrue();
        setup.IsCipher.Should().BeTrue();
        setup.BoardSeed.Should().Be(_seed);
        setup.TimerDuration.Should().Be(GameSetup.Tournament(GameMode.BigBoard).TimerDuration);
        HighScoreTable.For(setup).Should().Be(HighScoreTable.Seeded(GameMode.BigBoard, GameVariants.Cipher));
        HighScoreTable.For(setup).Should().NotBe(HighScoreTable.Seeded(GameMode.BigBoard));
    }

    [Fact]
    public void ACustomRound_TakesOneVariant_WithItsOwnRules()
    {
        GameSetup setup = GameSetup.Custom(GameMode.Standard, timerDuration: null, 4, hintsEnabled: true, GameVariants.Numbers);

        setup.Style.Should().Be(PlayStyle.Custom);
        setup.IsNumbers.Should().BeTrue();
        setup.HintsEnabled.Should().BeTrue("Custom keeps its hints choice in a variant");
        setup.IsRanked.Should().BeFalse("Custom stays unranked with a variant");
        StatisticsScope.For(setup).Should().Be(new StatisticsScope("Custom", "Standard", "Numbers"));
    }

    [Fact]
    public void NumbersAndCipherTogether_AreRefused_WithTheReason()
    {
        const GameVariants Both = GameVariants.Numbers | GameVariants.Cipher;
        GameSetup official = GameSetup.Tournament(GameMode.Standard);

        Action tournament = () => GameSetup.Tournament(GameMode.Standard, Both);
        Action coded = () => GameSetup.Tournament(GameMode.Standard, _seed, Both);
        Action custom = () => GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false, Both);
        Action constructed = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Tournament, Both, null, official.TimerDuration, official.MinimumWordLength);

        foreach (Action act in new[] { tournament, coded, custom, constructed })
        {
            act.Should().Throw<ArgumentException>().WithParameterName("variants").WithMessage(VariantRules.CombinedVariantsProblem + "*");
        }

        VariantRules.Check(PlayStyle.Custom, Both).Should().Be(VariantRules.CombinedVariantsProblem);
        CustomRules.Validate(GameMode.Standard, null, 3, Both).Should().Equal(VariantRules.CombinedVariantsProblem);
        CustomRules.Validate(GameMode.Standard, null, 3, GameVariants.Cipher).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlayStyle.Casual, "A Casual round is played with letters, so it can't use Cipher. Choose Custom with no timer for an untimed Cipher round.")]
    [InlineData(PlayStyle.Daily, "A Daily is played with letters, the same for everyone, so it can't use Cipher.")]
    [InlineData(PlayStyle.Practice, "A Practice replays a Daily, which is played with letters, so it can't use Cipher.")]
    [InlineData(PlayStyle.Arcade, "Arcade rounds can't use Cipher: Numbers and Cipher are for Tournament and Custom rounds.")]
    public void AVariant_OutsideTournamentAndCustom_IsRefused_WithTheReason(PlayStyle style, string reason)
    {
        VariantRules.Check(style, GameVariants.Cipher).Should().Be(reason);
        VariantRules.Check(style, GameVariants.None).Should().BeNull("plain letters are always allowed");
        VariantRules.AllowsDisplayVariants(style).Should().BeFalse();
    }

    [Fact]
    public void ACasualDailyOrPracticeSetup_WithAVariant_IsRefused()
    {
        var date = new DateOnly(2026, 10, 20);
        GameSetup daily = GameSetup.Daily(GameMode.Standard, date);

        Action casual = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Casual, GameVariants.Numbers, null, null, 3, hintsEnabled: true);
        Action dailyCipher = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.Cipher, daily.BoardSeed, daily.TimerDuration, 3, dailyDate: date);
        Action practice = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Practice, GameVariants.Seeded | GameVariants.Numbers, _seed, daily.TimerDuration, 3);

        casual.Should().Throw<ArgumentException>().WithParameterName("variants").WithMessage("A Casual round is played with letters*");
        dailyCipher.Should().Throw<ArgumentException>().WithParameterName("variants").WithMessage("A Daily is played with letters*");
        practice.Should().Throw<ArgumentException>().WithParameterName("variants").WithMessage("A Practice replays a Daily*");
    }

    [Fact]
    public void TheVariantFactories_TakeOnlyADisplayVariant()
    {
        Action seededFlag = () => GameSetup.Tournament(GameMode.Standard, GameVariants.Seeded);
        Action customSeeded = () => GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false, GameVariants.Seeded);

        seededFlag.Should().Throw<ArgumentException>().WithParameterName("variant");
        customSeeded.Should().Throw<ArgumentException>().WithParameterName("variant");
        GameSetup.Tournament(GameMode.Standard, GameVariants.None).Should().Be(GameSetup.Tournament(GameMode.Standard));
    }

    [Fact]
    public void TheDisplayVariant_IgnoresWhereTheBoardCameFrom()
    {
        VariantRules.DisplayVariantOf(GameVariants.Cipher | GameVariants.Seeded).Should().Be(GameVariants.Cipher);
        VariantRules.DisplayVariantOf(GameVariants.Seeded).Should().Be(GameVariants.None);
        VariantRules.NameOf(GameVariants.Numbers | GameVariants.Seeded).Should().Be("Numbers");
        VariantRules.NameOf(GameVariants.None).Should().BeEmpty();
        GameSetup.Tournament(GameMode.Standard, _seed).DisplayVariant.Should().Be(GameVariants.None);
    }

    [Fact]
    public void AVariantSetup_IsSavedAndReadBack_WithItsVariant()
    {
        GameSetup[] setups =
        [
            GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers),
            GameSetup.Tournament(GameMode.SuperBoard, _seed, GameVariants.Cipher),
            GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(5), 4, hintsEnabled: true, GameVariants.Cipher),
        ];

        foreach (GameSetup setup in setups)
        {
            GameSetupJson.TryParse(GameSetupJson.ToJson(setup), out GameSetup? parsed).Should().BeTrue();
            parsed.Should().Be(setup);
        }

        GameSetupJson.TryParse(
                """{"version":3,"board":"Standard","style":"Tournament","variants":"Cipher,Numbers","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":false,"date":null}""",
                out _)
            .Should().BeFalse("a saved setup with both variants is refused like any invalid setup");
    }
}
