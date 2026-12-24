// <copyright file="AmbientFieldTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// A look's ambient particles: the scene opens already alive, Low quality shows about 60% of High's particles, reduced
/// motion shows none, and a host can redraw just where the particles are.
/// </summary>
public sealed class AmbientFieldTests
{
    // A large area, so the emission rate averages out: 16 megapixels.
    private static readonly FxRect _area = new(0f, 0f, 4000f, 4000f);

    [Fact]
    public void AnAmbientScene_OpensAlreadyAlive_AndKeepsTheHostTicking()
    {
        using FxEngine engine = Create(FxQualityMode.High);

        engine.Apply(new SetAmbientCommand(AmbientPresets.DustMotesId, _area));

        engine.ParticleCount.Should().BeGreaterThan(0, "the preset's warm-up seconds are simulated at once");
        engine.Ambient.Should().BeSameAs(AmbientPresets.DustMotes.Ambient);
        engine.IsIdle.Should().BeFalse("the field keeps emitting, so the host keeps ticking");
    }

    [Fact]
    public void LowQuality_ShowsAboutSixtyPercentOfHighsParticles()
    {
        using FxEngine high = Create(FxQualityMode.High);
        using FxEngine low = Create(FxQualityMode.Low);

        high.Apply(new SetAmbientCommand(AmbientPresets.DustMotesId, _area));
        low.Apply(new SetAmbientCommand(AmbientPresets.DustMotesId, _area));
        Run(high, seconds: 10);
        Run(low, seconds: 10);

        high.ParticleCount.Should().BeGreaterThan(200);
        ((double)low.ParticleCount / high.ParticleCount).Should().BeApproximately(FxRenderPolicy.LowTierParticleFraction, 0.1);
    }

    [Fact]
    public void ReducedMotion_ShowsNoParticles_AndLetsTheHostRest()
    {
        using FxEngine engine = Create(FxQualityMode.High, reducedMotion: true);

        engine.Apply(new SetAmbientCommand(AmbientPresets.CafeSteamId, _area));
        Run(engine, seconds: 5);

        engine.ParticleCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void TurningReducedMotionOn_ClearsTheParticlesAtOnce()
    {
        using FxEngine engine = Create(FxQualityMode.High);
        engine.Apply(new SetAmbientCommand(AmbientPresets.HallGlintsId, _area));
        engine.ParticleCount.Should().BeGreaterThan(0, "control");

        engine.Apply(new SetReducedMotionCommand(true));

        engine.ParticleCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void ClearingTheAmbient_StopsTheEmission_AndTheParticlesDieOut()
    {
        using FxEngine engine = Create(FxQualityMode.High);
        engine.Apply(new SetAmbientCommand(AmbientPresets.DustMotesId, _area));

        engine.Apply(new SetAmbientCommand(null, _area));
        Run(engine, seconds: 12);

        engine.Ambient.Should().BeNull();
        engine.ParticleCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void EveryParticle_IsInsideTheBoxesAHostRedraws()
    {
        using FxEngine engine = Create(FxQualityMode.High);
        engine.Apply(new SetAmbientCommand(AmbientPresets.CafeSteamId, new FxRect(0f, 0f, 1280f, 800f)));
        Run(engine, seconds: 3);
        var boxes = new FxRect[engine.ParticleCount];

        engine.TryCopyParticleBounds(boxes, out int count).Should().BeTrue();
        engine.TryGetParticleBounds(out FxRect all).Should().BeTrue();

        count.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(engine.ParticleCount);
        boxes.Take(count).Should().OnlyContain(box => box.Width > 0 && box.Height > 0
            && box.X >= all.X - 0.01f && box.Y >= all.Y - 0.01f && box.Right <= all.Right + 0.01f && box.Bottom <= all.Bottom + 0.01f);
        engine.TryCopyParticleBounds(new FxRect[count - 1], out _).Should().BeFalse("a buffer too small for every particle is reported");
    }

    private static FxEngine Create(FxQualityMode quality, bool reducedMotion = false) => new(new FxEngineOptions
    {
        Presets = AmbientPresets.CreateLibrary(),
        Quality = quality,
        ReducedMotion = reducedMotion,
        ParticleCapacity = 4096,
        WarmupOnFirstFrame = false,
    });

    private static void Run(FxEngine engine, double seconds)
    {
        for (int i = 0; i < (int)(seconds / FxClock.FixedDelta); i++)
        {
            engine.Step();
        }
    }
}
