// <copyright file="ShaderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

public sealed class ShaderTests
{
    [Fact]
    public void BuiltInEffects_Compile_AndExposeTheirUniforms()
    {
        using SkslShaderEffect glow = BuiltInShaders.CreateGlow();
        using SkslShaderEffect shimmer = BuiltInShaders.CreateShimmer();

        glow.Name.Should().Be(FxShaderNames.Glow);
        glow.UniformNames.Should().Contain(["size", "radius", "spread", "color"]);
        shimmer.UniformNames.Should().Contain(["size", "radius", "progress", "color"]);
    }

    [Fact]
    public void InvalidSksl_FailsLoudly_WithTheCompilerMessage() =>
        FluentActions.Invoking(() => new SkslShaderEffect("broken", "half4 main(float2 xy) { return nonsense; }", static (_, _, _) => { }))
            .Should().Throw<InvalidOperationException>().WithMessage("*broken*nonsense*");

    [Fact]
    public void Glow_DrawsOutsideTheShape_AndShimmerOnlyInside()
    {
        using SKSurface surface = FxTestScene.CreateSurface(100);
        using var paint = new SKPaint();
        using SkslShaderEffect glow = BuiltInShaders.CreateGlow();
        using SkslShaderEffect shimmer = BuiltInShaders.CreateShimmer();
        var parameters = new FxShaderParameters(40f, 40f, 6f, 0.5f, 8f, SKColors.Gold);

        using (SKShader shader = glow.CreateShader(in parameters))
        {
            paint.Shader = shader;
            surface.Canvas.Translate(30f, 30f);
            surface.Canvas.DrawRect(-30f, -30f, 100f, 100f, paint);
        }

        using (SKPixmap pixmap = surface.PeekPixels())
        {
            pixmap.GetPixelColor(25, 50).Alpha.Should().BeGreaterThan(0, "the glow spreads outside the rectangle");
            pixmap.GetPixelColor(2, 2).Alpha.Should().Be(0, "the glow fades out with distance");
        }

        surface.Canvas.Clear(SKColors.Transparent);
        using (SKShader shader = shimmer.CreateShader(in parameters))
        {
            paint.Shader = shader;
            surface.Canvas.DrawRect(-30f, -30f, 100f, 100f, paint);
        }

        using (SKPixmap pixmap = surface.PeekPixels())
        {
            pixmap.GetPixelColor(25, 50).Alpha.Should().Be(0, "the shimmer is clipped to the shape");
        }
    }

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The library takes ownership of registered effects and disposes them.")]
    public void Library_AcceptsPluggedInEffects_AndReplacesByName()
    {
        using FxShaderLibrary library = FxShaderLibrary.CreateDefault();
        const string Source = "uniform half4 color; half4 main(float2 xy) { return color; }";
        var flat = new SkslShaderEffect("flat", Source, static (uniforms, _, p) => uniforms["color"] = p.PremultipliedColor());

        library.Register(flat);

        library.Names.Should().BeEquivalentTo(FxShaderNames.Glow, FxShaderNames.Shimmer, "flat");
        library.TryGet("flat", out IFxShaderEffect? found).Should().BeTrue();
        found.Should().BeSameAs(flat);
        library.TryGet("missing", out _).Should().BeFalse();
    }

    [Fact]
    public void Quantized_SnapsDistancesAndProgress()
    {
        var parameters = new FxShaderParameters(40.2f, 39.8f, 6.1f, 0.51f, 8.3f, SKColors.White);

        FxShaderParameters snapped = parameters.Quantized();

        snapped.Width.Should().Be(40f);
        snapped.Height.Should().Be(40f);
        snapped.CornerRadius.Should().Be(6f);
        snapped.Spread.Should().Be(8.5f);
        snapped.Progress.Should().Be(16f / FxShaderParameters.ProgressSteps);
    }

    [Fact]
    public void RepeatedFrames_ReuseCachedShaders()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        using SKSurface surface = FxTestScene.CreateSurface();
        FxRenderContext context = FxTestScene.RasterContext();

        // Effects of one round run into the next, so the second round still meets new parameters; the third does not.
        RunRound(engine, surface, context, 0);
        RunRound(engine, surface, context, FxTestScene.ScriptSteps);
        int warmed = engine.CachedShaderCount;

        RunRound(engine, surface, context, FxTestScene.ScriptSteps * 2);

        warmed.Should().BeGreaterThan(0);
        engine.CachedShaderCount.Should().Be(warmed, "a repeated round needs no new shader instances");
    }

    private static void RunRound(FxEngine engine, SKSurface surface, FxRenderContext context, int firstFrame)
    {
        for (int frame = firstFrame; frame < firstFrame + FxTestScene.ScriptSteps; frame++)
        {
            FxTestScene.ApplyScriptStep(engine, frame);
            engine.Step();
            engine.Render(surface.Canvas, context);
        }
    }
}
