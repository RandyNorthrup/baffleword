// <copyright file="TitlePresetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The title props' world hints. Each world has its own short burst of particles, played on the prop's box
/// by name; it draws something, keeps to about a second and a half and then leaves nothing behind. An unknown name
/// plays nothing.
/// </summary>
public sealed class TitlePresetTests
{
    private static readonly FxRect _prop = new(120f, 100f, 120f, 160f);

    public static TheoryData<string> Ids => new(TitlePresets.Ids);

    [Fact]
    public void TheTitleLibrary_HasOneHintPerWorld_InWorldOrder()
    {
        FxPresetLibrary library = TitlePresets.CreateLibrary();

        library.All.Select(preset => preset.Id).Should().Equal(
            "title.petals", "title.snow", "title.embers", "title.spray", "title.sand", "title.sparks", "title.runes", "title.stars", "title.pixels", "title.fireflies");
        TitlePresets.Ids.Should().Equal(library.All.Select(preset => preset.Id));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void AHint_IsShort_AndQuiet(string id)
    {
        TitlePresets.CreateLibrary().TryGet(id, out FxEffectPreset? preset).Should().BeTrue();

        preset!.Emitters.Should().NotBeEmpty();
        preset.Emitters.Max(emitter => emitter.Delay.Max + emitter.Life.Max).Should().BeLessThanOrEqualTo(2f, "a hint is a nod, not a show");
        preset.Emitters.Sum(emitter => emitter.Count).Should().BeInRange(5, 40, "a few particles, never a burst that hides the table");
        preset.Shake.Should().Be(0, "a hint never shakes the screen");
        foreach (FxEmitterSpec emitter in preset.Emitters)
        {
            emitter.Ramp.At(1f).Alpha.Should().Be(0, $"{emitter.Name}'s particles fade out instead of vanishing");
            emitter.RampVariants.Should().OnlyContain(ramp => ramp.At(1f).Alpha == 0, $"every color of {emitter.Name} fades out");
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void APlayedHint_DrawsOnItsBox_AndThenLeavesNothingBehind(string id)
    {
        using FxEngine engine = Create();
        using SKSurface surface = FxTestScene.CreateSurface();

        engine.Apply(new PresetPlayedCommand(id, _prop));
        int peak = 0;
        bool overProp = false;
        for (int frame = 1; frame <= 90; frame++)
        {
            engine.Step();
            if (frame % 6 == 0)
            {
                surface.Canvas.Clear(SKColors.Transparent);
                engine.Render(surface.Canvas, FxTestScene.RasterContext());
                peak = Math.Max(peak, FxTestScene.VisiblePixels(surface));
                overProp |= engine.TryGetParticleBounds(out FxRect bounds)
                    && bounds.X < _prop.Right && _prop.X < bounds.Right && bounds.Y < _prop.Bottom && _prop.Y < bounds.Bottom;
            }
        }

        peak.Should().BeGreaterThan(100, $"{id} draws something you can see");
        overProp.Should().BeTrue("the hint plays on the prop");

        Run(engine, 1.5);
        engine.ParticleCount.Should().Be(0, $"{id} is over in under three seconds");
    }

    [Fact]
    public void AnUnknownHint_PlaysNothing()
    {
        using FxEngine engine = Create();

        engine.Apply(new PresetPlayedCommand("title.confetti-cannon", _prop));
        Run(engine, 0.5);

        engine.ParticleCount.Should().Be(0);
        engine.ActiveEffectCount.Should().Be(0);
    }

    [Fact]
    public void APlayedHint_IsAnEffect_SoClearingEffectsRemovesIt()
    {
        using FxEngine engine = Create();
        var played = new PresetPlayedCommand(TitlePresets.SnowId, _prop);

        played.IsEffect.Should().BeTrue();
        engine.Apply(played);
        Run(engine, 0.3);
        engine.Apply(ClearEffectsCommand.Instance);

        engine.ParticleCount.Should().Be(0);
    }

    private static FxEngine Create() => new(new FxEngineOptions
    {
        Presets = TitlePresets.CreateLibrary(),
        Quality = FxQualityMode.High,
        ParticleCapacity = 1024,
        WarmupOnFirstFrame = false,
        AllowShadersOnRaster = true,
    });

    private static void Run(FxEngine engine, double seconds)
    {
        for (int i = 0; i < (int)(seconds / FxClock.FixedDelta); i++)
        {
            engine.Step();
        }
    }
}
