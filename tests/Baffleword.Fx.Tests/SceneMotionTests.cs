// <copyright file="SceneMotionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Baffleword.Fx.Scenes;
using Xunit;

/// <summary>
/// How a living scene moves: a slow drift of a few pixels that never repeats quickly, only at High quality with a depth
/// map and shaders, never under reduced motion; the ambient particles keep going at Low with fewer of them, and stop
/// under reduced motion.
/// </summary>
public sealed class SceneMotionTests
{
    [Fact]
    public void TheDrift_StaysWithinItsAmplitude_AndMovesGently()
    {
        const float Amplitude = 7.68f; // the placeholder scenes' 0.6% of a 1280 px screen
        float fastest = 0f;
        FxPoint previous = SceneDrift.Offset(0, Amplitude);
        for (int frame = 1; frame <= 60 * 120; frame++)
        {
            FxPoint now = SceneDrift.Offset(frame / 60.0, Amplitude);
            MathF.Abs(now.X).Should().BeLessThanOrEqualTo(Amplitude + 1e-4f);
            MathF.Abs(now.Y).Should().BeLessThanOrEqualTo((Amplitude * SceneDrift.VerticalShare) + 1e-4f);
            fastest = MathF.Max(fastest, MathF.Sqrt(MathF.Pow(now.X - previous.X, 2) + MathF.Pow(now.Y - previous.Y, 2)) * 60f);
            previous = now;
        }

        fastest.Should().BeLessThan(3f, "the scene drifts a couple of pixels a second at most, never a visible slide");
        fastest.Should().BeGreaterThan(0.5f, "control: it does move");
    }

    [Fact]
    public void TheDrift_TakesMinutesToRepeat_AndRestsWithNoAmplitude()
    {
        double cycle = SceneDrift.HorizontalPeriod * SceneDrift.VerticalPeriod;
        cycle.Should().BeGreaterThan(600, "the two swings line up again only after more than ten minutes");
        FxPoint start = SceneDrift.Offset(3.5, 6f);
        FxPoint later = SceneDrift.Offset(3.5 + cycle, 6f);
        later.X.Should().BeApproximately(start.X, 1e-3f);
        later.Y.Should().BeApproximately(start.Y, 1e-3f);
        SceneDrift.Offset(42, 0f).Should().Be(new FxPoint(0f, 0f));
    }

    [Theory]
    [InlineData(FxQualityMode.High, false, true, false, true, true, true, 1f)]
    [InlineData(FxQualityMode.High, false, false, true, true, true, true, 1f)]
    [InlineData(FxQualityMode.High, false, false, false, true, false, true, 1f)]
    [InlineData(FxQualityMode.High, false, true, false, false, false, true, 1f)]
    [InlineData(FxQualityMode.High, true, true, false, true, false, false, 1f)]
    [InlineData(FxQualityMode.Low, false, true, false, true, false, true, FxRenderPolicy.LowTierParticleFraction)]
    [InlineData(FxQualityMode.Low, true, true, false, true, false, false, FxRenderPolicy.LowTierParticleFraction)]
    [InlineData(FxQualityMode.Auto, false, true, false, true, true, true, 1f)]
    [InlineData(FxQualityMode.Auto, false, false, false, true, false, true, FxRenderPolicy.LowTierParticleFraction)]
    public void ThePolicy_DriftsOnlyAtHighWithShadersAndDepth_AndKeepsParticlesUnlessMotionIsReduced(
        FxQualityMode mode,
        bool reducedMotion,
        bool hasGpu,
        bool shadersOnRaster,
        bool hasDepth,
        bool drifts,
        bool particles,
        float particleScale)
    {
        ScenePolicy policy = ScenePolicy.Resolve(mode, reducedMotion, hasGpu, shadersOnRaster, hasDepth);

        policy.Drifts.Should().Be(drifts);
        policy.ShowsParticles.Should().Be(particles);
        policy.ParticleScale.Should().Be(particleScale);
    }

    [Fact]
    public void TheDriftAmplitude_FollowsTheLook_ButNeverPassesTheCap()
    {
        SceneRenderer.Amplitude(SceneLayout.Default, 1000f).Should().BeApproximately(6f, 1e-4f);
        SceneRenderer.Amplitude(SceneLayout.Default with { Parallax = 0.5f }, 1000f).Should().BeApproximately(SceneLayout.MaxParallax * 1000f, 1e-4f);
        SceneRenderer.MarginFor(SceneLayout.Default, 1000f).Should().BeGreaterThan(SceneRenderer.Amplitude(SceneLayout.Default, 1000f), "the overscan covers the whole drift");
    }
}
