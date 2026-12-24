// <copyright file="EasingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

public sealed class EasingTests
{
    private const float Precision = 1e-5f;

    public static TheoryData<EaseKind> AllKinds()
    {
        var data = new TheoryData<EaseKind>();
        foreach (EaseKind kind in Enum.GetValues<EaseKind>())
        {
            data.Add(kind);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllKinds))]
    public void EveryCurve_StartsAtZero_AndEndsAtOne(EaseKind kind)
    {
        Ease.Apply(kind, 0f).Should().BeApproximately(0f, Precision);
        Ease.Apply(kind, 1f).Should().BeApproximately(1f, Precision);
    }

    [Theory]
    [MemberData(nameof(AllKinds))]
    public void CurvesWithoutOvershoot_StayWithinUnitRange(EaseKind kind)
    {
        EaseKind flat = Ease.WithoutOvershoot(kind);
        for (int i = 0; i <= 100; i++)
        {
            Ease.Apply(flat, i / 100f).Should().BeInRange(-Precision, 1f + Precision, $"{flat} at {i}%");
        }
    }

    [Theory]
    [InlineData(EaseKind.Linear, 0.25f, 0.25f)]
    [InlineData(EaseKind.InQuad, 0.5f, 0.25f)]
    [InlineData(EaseKind.OutQuad, 0.5f, 0.75f)]
    [InlineData(EaseKind.InCubic, 0.5f, 0.125f)]
    [InlineData(EaseKind.OutCubic, 0.5f, 0.875f)]
    [InlineData(EaseKind.InOutCubic, 0.5f, 0.5f)]
    [InlineData(EaseKind.InOutCubic, 0.25f, 0.0625f)]
    [InlineData(EaseKind.InExpo, 0.5f, 0.03125f)]
    [InlineData(EaseKind.OutExpo, 0.5f, 0.96875f)]
    [InlineData(EaseKind.OutBounce, 0.5f, 0.765625f)]
    [InlineData(EaseKind.OutBounce, 1f / 2.75f, 1f)]
    [InlineData(EaseKind.InBounce, 0.5f, 0.234375f)]
    [InlineData(EaseKind.OutSine, 0.5f, 0.70710677f)]
    [InlineData(EaseKind.InOutSine, 0.5f, 0.5f)]
    public void Curves_MatchKnownValues(EaseKind kind, float t, float expected) =>
        Ease.Apply(kind, t).Should().BeApproximately(expected, Precision);

    [Fact]
    public void OutBack_OvershootsAboutTenPercent_AndInBackPullsBack()
    {
        float peak = Enumerable.Range(0, 1001).Max(i => Ease.OutBack(i / 1000f));
        float dip = Enumerable.Range(0, 1001).Min(i => Ease.InBack(i / 1000f));

        peak.Should().BeApproximately(1.1f, 0.01f);
        dip.Should().BeApproximately(-0.1f, 0.01f);
        Ease.OutBack(0.5f, 0f).Should().BeApproximately(Ease.OutCubic(0.5f), Precision, "zero overshoot is a cubic");
    }

    [Fact]
    public void Elastic_RingsPastOne_AndSpringOvershootsOnceThenSettles()
    {
        float elasticPeak = Enumerable.Range(0, 1001).Max(i => Ease.OutElastic(i / 1000f));
        float springPeak = Enumerable.Range(0, 1001).Max(i => Ease.Spring(i / 1000f));

        elasticPeak.Should().BeGreaterThan(1.3f);
        springPeak.Should().BeInRange(1.1f, 1.3f);
        Ease.Spring(0.95f).Should().BeApproximately(1f, 0.02f, "the spring has settled near the end");
    }

    [Fact]
    public void Helpers_ClampLerpAndSmoothstep()
    {
        Ease.Clamp01(-2f).Should().Be(0f);
        Ease.Clamp01(3f).Should().Be(1f);
        Ease.Lerp(10f, 20f, 0.25f).Should().Be(12.5f);
        Ease.Progress(1.5f, 1f, 2f).Should().Be(0.25f);
        Ease.Smoothstep(0f, 1f, 0.5f).Should().Be(0.5f);
        Ease.Smoothstep(0f, 1f, 0.25f).Should().BeApproximately(0.15625f, Precision);
    }

    [Fact]
    public void Overshoots_IdentifiesBackElasticBounceAndSpring()
    {
        Ease.Overshoots(EaseKind.OutBack).Should().BeTrue();
        Ease.Overshoots(EaseKind.InOutElastic).Should().BeTrue();
        Ease.Overshoots(EaseKind.OutBounce).Should().BeTrue();
        Ease.Overshoots(EaseKind.Spring).Should().BeTrue();
        Ease.Overshoots(EaseKind.OutCubic).Should().BeFalse();
        Ease.Overshoots(EaseKind.InOutExpo).Should().BeFalse();
    }
}
