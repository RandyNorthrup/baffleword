// <copyright file="ArcadeScoringTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// Arcade scoring. Base points are the Tournament length table ×100, each letter adds its rarity bonus on
/// the board's own dice (10 × tier², tier = log2 of how much rarer it is than the most common letter), and the total is
/// multiplied by the tiles (Gold ×2 each), the combo meter and Fever.
/// </summary>
public sealed class ArcadeScoringTests
{
    [Fact]
    public void AFullGoldenBoardAndFeverCannotWrapTheSavedScore()
    {
        var scoring = new ArcadeScoring(GameMode.SuperBoard);
        var gold = new ArcadeTile { Id = 0, Die = 0, Face = "A", Modifier = new GoldModifier() };
        WordScore result = scoring.Score("COUNTERREVOLUTIONARIES", Enumerable.Repeat(gold, 22), 300, 2);
        result.Total.Should().Be(int.MaxValue);
        scoring.Score("CAT", Enumerable.Repeat(gold, 32), 100, 1).TileMultiplier.Should().Be(int.MaxValue);
    }

    [Fact]
    public void TheStandardDice_GiveTheGoldenRarityTiers()
    {
        // Counted by hand from DiceSet.StandardDice (QU counts Q and U): E is on 11 faces, T on 9, ... J, K, Q, X, Z on 1.
        LetterRarity rarity = LetterRarity.For(GameMode.Standard);
        string tiers = string.Concat(Enumerable.Range('A', 26).Select(letter => rarity.TierOf((char)letter).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        tiers.Should().Be("12220221133121123110122323");
        rarity.CountOf('E').Should().Be(11);
        rarity.CountOf('Q').Should().Be(1);
        rarity.CountOf('u').Should().Be(4, "case does not matter, and QU's U counts");
        var scoring = new ArcadeScoring(GameMode.Standard);
        scoring.RarityBonusOf('Z').Should().Be(90);
        scoring.RarityBonusOf('M').Should().Be(40);
        scoring.RarityBonusOf('S').Should().Be(10);
        scoring.RarityBonusOf('E').Should().Be(0);
        scoring.RarityBonusOf('-').Should().Be(0);
        scoring.RarityBonusOf("JUMP").Should().Be(90 + 10 + 40 + 40);
    }

    [Fact]
    public void ALetterOnNoFace_IsTheRarestTier()
    {
        var rarity = new LetterRarity([new Die("A", "A", "A", "A", "A", "B")]);

        rarity.TierOf('A').Should().Be(0);
        rarity.TierOf('B').Should().Be(2, "log2(5 / 1) = 2.32 rounds to 2");
        rarity.TierOf('C').Should().Be(LetterRarity.MaximumTier, "no face shows C");
    }

    [Theory]
    [InlineData("TEE", 100)]
    [InlineData("TENT", 100 + 10)]
    [InlineData("TENSE", 200 + 10 + 10)]
    [InlineData("SETTEE", 300 + 10)]
    [InlineData("ENTENTE", 500 + 10 + 10)]
    [InlineData("TEENSIEST", 1100 + 10 + 10 + 10 + 10)]
    public void BasePoints_AreTheTournamentLengthTable_TimesAHundred_PlusRarity(string word, int expected)
    {
        WordScore score = new ArcadeScoring(GameMode.Standard).Score(word, [], 100, 1);

        score.Total.Should().Be(expected);
        (score.BasePoints + score.RarityBonus).Should().Be(expected);
    }

    [Fact]
    public void TheBigBoard_UsesItsOwnLengthTableAndDice()
    {
        var scoring = new ArcadeScoring(GameMode.BigBoard);

        scoring.Score("TEENS", [], 100, 1).BasePoints.Should().Be(200);
        scoring.Rarity.Should().BeSameAs(LetterRarity.For(GameMode.BigBoard));
    }

    [Fact]
    public void Multipliers_Multiply_AndTheTotalRoundsHalfUp()
    {
        var scoring = new ArcadeScoring(GameMode.Standard);
        ArcadeTile plain = new() { Id = 0, Die = 0, Face = "A" };
        ArcadeTile gold = plain with { Modifier = new GoldModifier() };

        // JUMP: 100 base + 180 rarity = 280.
        scoring.Score("JUMP", [plain, gold], 100, 1).Total.Should().Be(560, "one Gold tile doubles the word");
        scoring.Score("JUMP", [gold, gold], 100, 1).Should().Be(new WordScore(100, 180, 4, 100, 1, 1120));
        scoring.Score("JUMP", [plain], 175, 1).Total.Should().Be(490, "280 × 1.75");
        scoring.Score("JUMP", [gold], 300, 2).Total.Should().Be(3360, "280 × 2 × 3 × 2");
        scoring.Score("TEE", [], 125, 1).Total.Should().Be(125);
        scoring.Score("TENT", [], 125, 1).Total.Should().Be(138, "110 × 1.25 = 137.5 rounds up");
    }

    [Fact]
    public void ScoringTunedOtherwise_ScalesTheBaseAndTheRarityBonus()
    {
        var scoring = new ArcadeScoring(GameMode.Standard, tuning: ArcadeTuning.Shipped with { PointsPerTournamentPoint = 10, RarityPointsPerTierSquared = 1 });

        // JUMP: 1 Tournament point × 10, plus tiers 3, 1, 2, 2 squared (9 + 1 + 4 + 4).
        scoring.Score("JUMP", [], 100, 1).Should().Be(new WordScore(10, 18, 1, 100, 1, 28));
        new ArcadeScoring(GameMode.Standard).Tuning.Should().BeSameAs(ArcadeCatalog.Default.Tuning);
    }

    [Fact]
    public void AComboBelowOneOrNoFever_IsRefused()
    {
        var scoring = new ArcadeScoring(GameMode.Standard);

        FluentActions.Invoking(() => scoring.Score("TEE", [], 99, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => scoring.Score("TEE", [], 100, 0)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
