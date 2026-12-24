// <copyright file="ComboAndFeverTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The combo meter builds ×1.0 to ×3.0 in steps of ×0.25 with every valid word, drains a step once 4 s pass
/// idle and another every second after, and loses two steps to a word that isn't one. Fever (a 7+ letter word, or a full
/// meter) doubles points for 10 s; a trigger during Fever starts its time over. Those numbers are the catalog's tuning,
/// and a meter or Fever tuned otherwise follows its own.
/// </summary>
public sealed class ComboAndFeverTests
{
    [Fact]
    public void ValidWords_BuildTheMultiplier_ToThreeTimes()
    {
        var combo = new ComboMeter();
        combo.MultiplierHundredths.Should().Be(100);

        bool[] filled = [.. Enumerable.Range(0, 10).Select(_ => combo.CountValidWord())];

        combo.Steps.Should().Be(8);
        combo.MultiplierHundredths.Should().Be(300);
        combo.IsFull.Should().BeTrue();
        combo.BestMultiplierHundredths.Should().Be(300);
        filled.Should().Equal(false, false, false, false, false, false, false, true, false, false);
    }

    [Theory]
    [InlineData(3_999, 4)]
    [InlineData(4_000, 3)]
    [InlineData(4_999, 3)]
    [InlineData(5_000, 2)]
    [InlineData(7_000, 0)]
    [InlineData(60_000, 0)]
    public void AnIdleMeter_DrainsAStepWhenTheWindowEnds_ThenEverySecond(int idleMilliseconds, int stepsLeft)
    {
        var combo = new ComboMeter();
        for (int i = 0; i < 4; i++)
        {
            combo.CountValidWord();
        }

        combo.Advance(TimeSpan.FromMilliseconds(idleMilliseconds));

        combo.Steps.Should().Be(stepsLeft);
    }

    [Fact]
    public void Draining_IsTheSame_WhetherTimePassesInOneStepOrMany()
    {
        var once = new ComboMeter();
        var often = new ComboMeter();
        for (int i = 0; i < 6; i++)
        {
            once.CountValidWord();
            often.CountValidWord();
        }

        int lostOnce = once.Advance(TimeSpan.FromMilliseconds(6_300));
        int lostOften = Enumerable.Range(0, 63).Sum(_ => often.Advance(TimeSpan.FromMilliseconds(100)));

        lostOnce.Should().Be(3);
        lostOften.Should().Be(3);
        often.Steps.Should().Be(once.Steps);
    }

    [Fact]
    public void AValidWord_StartsTheWindowOver()
    {
        var combo = new ComboMeter();
        combo.CountValidWord();
        combo.CountValidWord();

        combo.Advance(TimeSpan.FromSeconds(3.9));
        combo.CountValidWord();
        combo.Advance(TimeSpan.FromSeconds(3.9));

        combo.Steps.Should().Be(3, "every word within 4 s of the last keeps the meter whole");
        combo.Idle.Should().Be(TimeSpan.FromSeconds(3.9));
    }

    [Fact]
    public void AnInvalidWord_CostsTwoSteps_ButNeverBelowZero()
    {
        var combo = new ComboMeter();
        for (int i = 0; i < 3; i++)
        {
            combo.CountValidWord();
        }

        combo.CountInvalidWord().Should().Be(2);
        combo.Steps.Should().Be(1);
        combo.CountInvalidWord().Should().Be(1);
        combo.Steps.Should().Be(0);
        combo.BestMultiplierHundredths.Should().Be(175, "the best is kept");
    }

    [Theory]
    [InlineData(0, ComboHeat.Cool)]
    [InlineData(2, ComboHeat.Cool)]
    [InlineData(3, ComboHeat.Warm)]
    [InlineData(5, ComboHeat.Warm)]
    [InlineData(6, ComboHeat.Hot)]
    [InlineData(7, ComboHeat.Hot)]
    [InlineData(8, ComboHeat.WhiteHot)]
    public void TheMeter_HeatsFromBlueToWhiteHot(int steps, ComboHeat heat)
    {
        var combo = new ComboMeter();
        for (int i = 0; i < steps; i++)
        {
            combo.CountValidWord();
        }

        combo.Heat.Should().Be(heat);
        combo.Fill.Should().Be(steps / 8.0);
    }

    [Fact]
    public void Fever_DoublesPointsForTenSeconds_AndARefreshIsNotANewFever()
    {
        var fever = new FeverState();
        fever.CurrentMultiplier.Should().Be(1);

        fever.Start().Should().BeTrue();
        fever.Advance(TimeSpan.FromSeconds(6)).Should().BeFalse();
        fever.Start().Should().BeFalse("a trigger during Fever starts its time over");
        fever.Remaining.Should().Be(TimeSpan.FromSeconds(10));
        fever.Count.Should().Be(1);
        fever.CurrentMultiplier.Should().Be(2);

        fever.Advance(TimeSpan.FromSeconds(9.9)).Should().BeFalse();
        fever.Advance(TimeSpan.FromSeconds(0.1)).Should().BeTrue("Fever ends exactly at ten seconds");
        fever.IsActive.Should().BeFalse();
        fever.Advance(TimeSpan.FromSeconds(1)).Should().BeFalse();
        fever.Start().Should().BeTrue();
        fever.Count.Should().Be(2);
    }

    [Theory]
    [InlineData("STRAINS", true)]
    [InlineData("QUIETER", true)]
    [InlineData("STRAIN", false)]
    public void AWordOfSevenLettersOrMore_StartsFever(string word, bool starts) =>
        new FeverState().StartsFever(word).Should().Be(starts);

    [Fact]
    public void TheShippedNumbers_AreTheCatalogsTuning()
    {
        new ComboMeter().Tuning.Should().BeSameAs(ArcadeCatalog.Default.Tuning.Combo);
        new FeverState().Tuning.Should().BeSameAs(ArcadeCatalog.Default.Tuning.Fever);
    }

    [Fact]
    public void AMeterTunedOtherwise_FollowsItsOwnSteps_DrainAndHeat()
    {
        ComboTuning tuning = ArcadeTuning.Shipped.Combo with
        {
            MaximumSteps = 4,
            HundredthsPerStep = 50,
            InvalidWordPenalty = 1,
            Window = TimeSpan.FromSeconds(2),
            DrainInterval = TimeSpan.FromSeconds(0.5),
            WarmSteps = 1,
            HotSteps = 3,
        };
        var combo = new ComboMeter(tuning);

        bool[] filled = [.. Enumerable.Range(0, 4).Select(_ => combo.CountValidWord())];
        filled.Should().Equal(false, false, false, true);
        combo.MultiplierHundredths.Should().Be(300);
        combo.Heat.Should().Be(ComboHeat.WhiteHot);
        combo.CountInvalidWord().Should().Be(1);
        combo.Heat.Should().Be(ComboHeat.Hot);

        combo.Advance(TimeSpan.FromSeconds(2.5)).Should().Be(2, "one step when the 2 s window ends, another half a second later");
        combo.Heat.Should().Be(ComboHeat.Warm);
    }

    [Fact]
    public void FeverTunedOtherwise_FollowsItsOwnMultiplierLengthAndTime()
    {
        var fever = new FeverState(ArcadeTuning.Shipped.Fever with { Multiplier = 3, WordLength = 6, Duration = TimeSpan.FromSeconds(5) });

        fever.StartsFever("STRAIN").Should().BeTrue();
        fever.Start();
        fever.CurrentMultiplier.Should().Be(3);
        fever.Advance(TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    [Fact]
    public void ATuningWithNoStepsOrNoTime_IsRefused()
    {
        FluentActions.Invoking(() => new ComboMeter(ArcadeTuning.Shipped.Combo with { MaximumSteps = 0 })).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ComboMeter(ArcadeTuning.Shipped.Combo with { DrainInterval = TimeSpan.Zero })).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new FeverState(ArcadeTuning.Shipped.Fever with { Duration = TimeSpan.Zero })).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new FeverState(ArcadeTuning.Shipped.Fever with { Multiplier = 0 })).Should().Throw<ArgumentOutOfRangeException>();
    }
}
