// <copyright file="DeterminismTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The same seed and the same commands at the same fixed steps render identical pixels.
/// </summary>
public sealed class DeterminismTests
{
    private static readonly HashSet<int> _renderSteps = [6, 14, 22, 30, 45, 52, 66, 89];

    [Fact]
    public void SameSeedAndCommands_RenderIdenticalPixelHashesAcrossRuns()
    {
        string first;
        string second;
        using (FxEngine engine = FxTestScene.CreateEngine(seed: 1234u))
        {
            first = FxTestScene.RunAndHash(engine, FxTestScene.ScriptSteps, _renderSteps);
        }

        using (FxEngine engine = FxTestScene.CreateEngine(seed: 1234u))
        {
            second = FxTestScene.RunAndHash(engine, FxTestScene.ScriptSteps, _renderSteps);
        }

        second.Should().Be(first, "an identical seed and script must reproduce every pixel");
    }

    [Fact]
    public void SameSeedAndCommands_OnHighTier_RenderIdenticalPixelHashes()
    {
        using FxEngine a = FxTestScene.CreateEngine(seed: 77u, quality: FxQualityMode.High);
        using FxEngine b = FxTestScene.CreateEngine(seed: 77u, quality: FxQualityMode.High);

        FxTestScene.RunAndHash(b, FxTestScene.ScriptSteps, _renderSteps)
            .Should().Be(FxTestScene.RunAndHash(a, FxTestScene.ScriptSteps, _renderSteps));
    }

    [Fact]
    public void DifferentSeeds_RenderDifferentPixels()
    {
        using FxEngine a = FxTestScene.CreateEngine(seed: 1u);
        using FxEngine b = FxTestScene.CreateEngine(seed: 2u);

        FxTestScene.RunAndHash(b, FxTestScene.ScriptSteps, _renderSteps)
            .Should().NotBe(FxTestScene.RunAndHash(a, FxTestScene.ScriptSteps, _renderSteps), "the seed drives every random draw");
    }

    [Fact]
    public void ScriptedRound_DrawsVisibleEffects()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        using SKSurface surface = FxTestScene.CreateSurface();
        for (int frame = 0; frame < 24; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Step();
        }

        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        FxTestScene.VisiblePixels(surface).Should().BeGreaterThan(2000, "the hash tests must not pass on blank frames");
    }

    [Fact]
    public void Advance_IsFrameRateIndependent()
    {
        using FxEngine at60 = FxTestScene.CreateEngine(seed: 9u);
        using FxEngine at120 = FxTestScene.CreateEngine(seed: 9u);
        for (int frame = 0; frame < FxTestScene.ScriptSteps; frame++)
        {
            FxTestScene.ApplyScriptStep(at60, frame);
            FxTestScene.ApplyScriptStep(at120, frame);
            at60.Advance(1.0 / 60.0).Should().Be(1);
            at120.Advance(1.0 / 120.0);
            at120.Advance(1.0 / 120.0);
        }

        at120.Clock.StepCount.Should().Be(at60.Clock.StepCount);
        at120.RandomState.Should().Be(at60.RandomState);
        at120.ParticleCount.Should().Be(at60.ParticleCount);
    }

    [Fact]
    public void Warmup_DoesNotChangeTheSimulation()
    {
        using FxEngine plain = FxTestScene.CreateEngine(seed: 42u);
        using FxEngine warmed = FxTestScene.CreateEngine(seed: 42u);
        warmed.Warmup(FxTestScene.RasterContext());

        warmed.RandomState.Should().Be(plain.RandomState);
        FxTestScene.RunAndHash(warmed, FxTestScene.ScriptSteps, _renderSteps)
            .Should().Be(FxTestScene.RunAndHash(plain, FxTestScene.ScriptSteps, _renderSteps));
    }
}
