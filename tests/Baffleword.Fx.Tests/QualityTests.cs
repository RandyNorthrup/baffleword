// <copyright file="QualityTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

public sealed class QualityTests
{
    [Theory]
    [InlineData(FxQualityMode.Auto, true, FxQuality.High)]
    [InlineData(FxQualityMode.Auto, false, FxQuality.Low)]
    [InlineData(FxQualityMode.High, false, FxQuality.High)]
    [InlineData(FxQualityMode.Low, true, FxQuality.Low)]
    public void ResolveTier_FollowsGpuAvailabilityOnlyInAuto(FxQualityMode mode, bool hasGpu, FxQuality expected) =>
        FxRenderPolicy.ResolveTier(mode, hasGpu).Should().Be(expected);

    [Fact]
    public void Engine_OnARasterCanvas_ResolvesAutoToLow()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.Auto);
        using SKSurface surface = FxTestScene.CreateSurface();

        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        engine.Policy.Quality.Should().Be(FxQuality.Low);
        engine.Policy.UsesShaders.Should().BeFalse();
    }

    [Fact]
    public void ExplicitHigh_OnARasterCanvas_SkipsShaderPasses_UnlessTheHostOptsIn()
    {
        using var production = new FxEngine(new FxEngineOptions { Quality = FxQualityMode.High, WarmupOnFirstFrame = false });
        using FxEngine capture = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        using SKSurface surface = FxTestScene.CreateSurface();

        production.Render(surface.Canvas, FxTestScene.RasterContext());
        capture.Render(surface.Canvas, FxTestScene.RasterContext());

        production.Policy.Quality.Should().Be(FxQuality.High, "the particle budget follows the preference");
        production.Policy.UsesShaders.Should().BeFalse("SkSL on the CPU costs 10 to 30 ms a frame");
        production.Policy.UsesBlur.Should().BeTrue();
        capture.Policy.UsesShaders.Should().BeTrue("offscreen captures opt in");
    }

    [Fact]
    public void Engine_AppliesQualityCommands()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.Auto);
        engine.SetBackend(hasGpu: true);
        engine.Policy.Quality.Should().Be(FxQuality.High);

        engine.Apply(new SetQualityCommand(FxQualityMode.Low));

        engine.QualityMode.Should().Be(FxQualityMode.Low);
        engine.Policy.Quality.Should().Be(FxQuality.Low);
    }

    [Fact]
    public void LowTier_SpawnsFewerParticlesThanHigh()
    {
        using FxEngine high = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        using FxEngine low = FxTestScene.CreateEngine(quality: FxQualityMode.Low);
        var word = new WordAcceptedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(2)], 8, 300);

        high.Apply(word);
        low.Apply(word);

        ((double)low.ParticlesSpawned / high.ParticlesSpawned).Should().BeInRange(0.5, 0.7);
    }

    [Fact]
    public void ScaleCount_KeepsOneParticleForNonEmptyLayers()
    {
        var policy = new FxRenderPolicy(FxQuality.Low, ReducedMotion: true);

        policy.ScaleCount(1f).Should().Be(1);
        policy.ScaleCount(0f).Should().Be(0);
        policy.ScaleCount(100f).Should().Be(21);
    }
}
