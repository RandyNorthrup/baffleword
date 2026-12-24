// <copyright file="ReducedMotionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// Reduced motion disables shake, hit-stop, flashes and overshoot and keeps about 35% of the particles,
/// independently of the quality tier.
/// </summary>
public sealed class ReducedMotionTests
{
    [Theory]
    [InlineData(FxQualityMode.Low)]
    [InlineData(FxQualityMode.High)]
    public void ReducedMotion_ShakesNothing_FlashesNothing_AndNeverSlowsTime(FxQualityMode quality)
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: quality, reducedMotion: true);
        MotionTrace trace = Trace(engine);

        trace.MaxShake.Should().Be(0f, "reduced motion must not shake the screen");
        trace.MaxWiggle.Should().Be(0f, "reduced motion must not shake tiles");
        trace.MaxFlash.Should().Be(0f, "reduced motion must not flash");
        trace.MinTimeScale.Should().Be(1f, "reduced motion must not hit-stop");
        engine.FlashParticlesSpawned.Should().Be(0, "flash particle layers are suppressed");
    }

    [Fact]
    public void FullMotion_SameRound_ShakesFlashesAndHitStops()
    {
        // Control for the test above: the scripted round really triggers every suppressed behavior.
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High, reducedMotion: false);
        MotionTrace trace = Trace(engine);

        trace.MaxShake.Should().BeGreaterThan(0f);
        trace.MaxWiggle.Should().BeGreaterThan(0f);
        trace.MaxFlash.Should().BeGreaterThan(0f);
        trace.MinTimeScale.Should().BeLessThan(1f);
        engine.FlashParticlesSpawned.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(FxQualityMode.Low)]
    [InlineData(FxQualityMode.High)]
    public void ReducedMotion_KeepsAboutAThirdOfTheParticles(FxQualityMode quality)
    {
        using FxEngine full = FxTestScene.CreateEngine(quality: quality);
        using FxEngine reduced = FxTestScene.CreateEngine(quality: quality, reducedMotion: true);
        Trace(full);
        Trace(reduced);

        double ratio = reduced.ParticlesSpawned / (double)full.ParticlesSpawned;

        ratio.Should().BeInRange(0.25, 0.5, "reduced motion keeps about 35% of the particles");
    }

    [Fact]
    public void TurningReducedMotionOn_StopsRunningShakeImmediately()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Apply(new WordRejectedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1)]));
        engine.Step();
        engine.CurrentShake.IsZero.Should().BeFalse();

        engine.Apply(new SetReducedMotionCommand(true));

        engine.CurrentShake.IsZero.Should().BeTrue();
        engine.CurrentWiggle.Should().Be(0f);
        engine.CurrentFlashAlpha.Should().Be(0f);
    }

    [Theory]
    [InlineData(FxQuality.High)]
    [InlineData(FxQuality.Low)]
    public void Policy_ReducedMotion_IsIndependentOfTier(FxQuality tier)
    {
        var reduced = new FxRenderPolicy(tier, ReducedMotion: true);
        var full = new FxRenderPolicy(tier, ReducedMotion: false);

        reduced.UsesShaders.Should().Be(full.UsesShaders, "the tier, not reduced motion, decides shader use");
        reduced.AllowsShake.Should().BeFalse();
        reduced.AllowsHitStop.Should().BeFalse();
        reduced.AllowsFlash.Should().BeFalse();
        reduced.AllowsOvershoot.Should().BeFalse();
        full.AllowsShake.Should().BeTrue();
        reduced.ParticleScale.Should().BeApproximately(full.ParticleScale * FxRenderPolicy.ReducedMotionParticleFraction, 1e-6f);
    }

    [Fact]
    public void Policy_ReducedMotion_FlattensOvershootingCurves()
    {
        var reduced = new FxRenderPolicy(FxQuality.High, ReducedMotion: true);

        foreach (EaseKind kind in Enum.GetValues<EaseKind>())
        {
            EaseKind adjusted = reduced.AdjustEase(kind);
            Ease.Overshoots(adjusted).Should().BeFalse($"{kind} must not overshoot under reduced motion");
        }
    }

    private static MotionTrace Trace(FxEngine engine)
    {
        float maxShake = 0f;
        float maxWiggle = 0f;
        float maxFlash = 0f;
        float minScale = 1f;
        for (int frame = 0; frame < FxTestScene.ScriptSteps; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Step();
            ShakeSample shake = engine.CurrentShake;
            maxShake = Math.Max(maxShake, Math.Max(Math.Abs(shake.OffsetX), Math.Max(Math.Abs(shake.OffsetY), Math.Abs(shake.RotationDegrees))));
            maxWiggle = Math.Max(maxWiggle, engine.CurrentWiggle);
            maxFlash = Math.Max(maxFlash, engine.CurrentFlashAlpha);
            minScale = Math.Min(minScale, engine.CurrentTimeScale);
        }

        return new MotionTrace(maxShake, maxWiggle, maxFlash, minScale);
    }

    private readonly record struct MotionTrace(float MaxShake, float MaxWiggle, float MaxFlash, float MinTimeScale);
}
