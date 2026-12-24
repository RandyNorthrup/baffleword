// <copyright file="WarmupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// Warm-up renders every registered preset once, offscreen at the target size.
/// </summary>
public sealed class WarmupTests
{
    [Fact]
    public void Warmup_RendersEveryRegisteredPresetExactlyOnce_AtTheTargetSize()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        var context = new FxRenderContext(null, 400f, 300f, 2f);

        FxWarmupReport report = engine.Warmup(context);

        report.PresetIds.Should().Equal(engine.Presets.All.Select(p => p.Id), "every preset renders once, in order");
        report.PresetIds.Should().OnlyHaveUniqueItems();
        report.FramesRendered.Should().Be(engine.Presets.All.Length);
        report.Width.Should().Be(800, "the offscreen surface uses device pixels of the target");
        report.Height.Should().Be(600);
        report.UsedGpu.Should().BeFalse();
        engine.LastWarmup.Should().BeSameAs(report);
    }

    [Fact]
    public void Warmup_CoversTheClassicPresets()
    {
        using FxEngine engine = FxTestScene.CreateEngine();

        FxWarmupReport report = engine.Warmup(FxTestScene.RasterContext());

        report.PresetIds.Should().BeEquivalentTo(
            FxPresetIds.TileSelect,
            FxPresetIds.PathTrail,
            FxPresetIds.WordBurst,
            FxPresetIds.InvalidShake,
            FxPresetIds.ScoreFloat,
            FxPresetIds.AchievementSparkle,
            FxPresetIds.HintPulse,
            FxPresetIds.HintTrail,
            FxPresetIds.CipherReveal);
    }

    [Fact]
    public void Warmup_IncludesPresetsRegisteredLater()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Presets.Register(ClassicPresets.TileSelect with { Id = "arcade.custom-pop" });

        FxWarmupReport report = engine.Warmup(FxTestScene.RasterContext());

        report.PresetIds.Should().Contain("arcade.custom-pop");
        report.PresetIds.Should().HaveCount(ClassicPresets.CreateLibrary().All.Length + 1);
    }

    [Fact]
    public void Warmup_LeavesTheMainWorldUntouched_AndFillsTheShaderCache()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        uint randomState = engine.RandomState;

        engine.Warmup(FxTestScene.RasterContext());

        engine.ParticleCount.Should().Be(0);
        engine.ActiveEffectCount.Should().Be(0);
        engine.Clock.StepCount.Should().Be(0);
        engine.RandomState.Should().Be(randomState);
        engine.CachedShaderCount.Should().BeGreaterThan(0, "the High tier warms the SkSL effects");
    }

    [Fact]
    public void FirstFrame_RunsWarmupAutomatically_WhenEnabled()
    {
        using var engine = new FxEngine(new FxEngineOptions { WarmupOnFirstFrame = true });
        using SKSurface surface = FxTestScene.CreateSurface();
        engine.IsIdle.Should().BeFalse("a pending warm-up keeps the host ticking");

        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        engine.LastWarmup.Should().NotBeNull();
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void WarmupCommand_RunsOnTheNextFrame()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        using SKSurface surface = FxTestScene.CreateSurface();
        engine.Render(surface.Canvas, FxTestScene.RasterContext());
        engine.LastWarmup.Should().BeNull();

        engine.Apply(WarmupCommand.Instance);
        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        engine.LastWarmup.Should().NotBeNull();
    }
}
