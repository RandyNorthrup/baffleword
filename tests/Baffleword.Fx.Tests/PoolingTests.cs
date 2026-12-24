// <copyright file="PoolingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// After warm-up, simulating, emitting and drawing frames does not allocate on the managed heap.
/// </summary>
public sealed class PoolingTests
{
    private const int MeasuredPasses = 3;
    private const int MeasuredFrames = FxTestScene.ScriptSteps * MeasuredPasses;

    [Theory]
    [InlineData(FxQualityMode.Low)]
    [InlineData(FxQualityMode.High)]
    public void SteadyStateFrames_DoNotAllocate(FxQualityMode quality)
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: quality);
        using SKSurface surface = FxTestScene.CreateSurface();
        FxRenderContext context = FxTestScene.RasterContext();

        // Warm-up: two passes of the round fill every pool, cache and label raster.
        RunFrames(engine, surface, context, 0, FxTestScene.ScriptSteps * 2);

        // Every pass plays the same script, so storage that isn't reused shows in each of them. What the runtime itself
        // allocates once (a method compiled again while the machine is busy) shows in one.
        long[] allocated = new long[MeasuredPasses];
        for (int pass = 0; pass < MeasuredPasses; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            RunFrames(engine, surface, context, FxTestScene.ScriptSteps * (pass + 2), FxTestScene.ScriptSteps);
            allocated[pass] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        engine.ParticlesSpawned.Should().BeGreaterThan(500, "the measured frames must exercise emission");
        allocated.Should().Contain(0, $"{FxTestScene.ScriptSteps} frames of simulation, emission and drawing must reuse pooled storage");
    }

    [Fact]
    public void SimulationOnly_DoesNotAllocate()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        for (int frame = 0; frame < FxTestScene.ScriptSteps; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Step();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < MeasuredFrames; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Advance(FxClock.StepSeconds);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    [Fact]
    public void BatchDraw_UsesTheAllocationFreeNativePath()
    {
        SkiaVertexInterop.IsNativePathAvailable.Should().BeTrue(
            $"SkiaSharp native {SkiaSharpVersion.Native} should expose the validated vertex entry points");
    }

    [Fact]
    public void FullPool_RecyclesInsteadOfGrowing()
    {
        var pool = new ParticlePool(8);
        for (int i = 0; i < 20; i++)
        {
            ref Particle p = ref pool.Spawn();
            p.Life = 1f;
            p.Ramp = ClassicPalette.GoldSpark;
        }

        pool.Count.Should().Be(8);
        pool.Capacity.Should().Be(8);
        pool.TotalSpawned.Should().Be(20);
        pool.TotalRecycled.Should().Be(12);
    }

    [Fact]
    public void Particles_DieAtEndOfLife_AndTheEngineGoesIdle()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Apply(new TileSelectedCommand(FxTestScene.Tile(5)));
        engine.ParticleCount.Should().BeGreaterThan(0);
        engine.IsIdle.Should().BeFalse();

        for (int i = 0; i < 120; i++)
        {
            engine.Step();
        }

        engine.ParticleCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void Update_AppliesGravityAndDrag()
    {
        var pool = new ParticlePool(4);
        ref Particle p = ref pool.Spawn();
        p.Life = 10f;
        p.Gravity = 600f;
        p.Drag = 2f;
        p.VelocityX = 100f;
        p.Ramp = ClassicPalette.GoldSpark;

        pool.Update(FxClock.FixedDelta, 0f);
        Particle moved = pool.Alive[0];

        moved.VelocityX.Should().BeApproximately(100f / (1f + (2f / 60f)), 1e-3f, "drag damps velocity");
        moved.VelocityY.Should().BeApproximately(600f / 60f, 1e-3f, "gravity accelerates downwards");
        moved.Y.Should().BeGreaterThan(0f);
    }

    private static void RunFrames(FxEngine engine, SKSurface surface, FxRenderContext context, int firstFrame, int count)
    {
        SKCanvas canvas = surface.Canvas;
        for (int frame = firstFrame; frame < firstFrame + count; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Step();
            canvas.Clear(SKColors.Transparent);
            engine.Render(canvas, context);
        }
    }
}
