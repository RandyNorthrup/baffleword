// <copyright file="SpriteAuraTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The enraged aura is tinted with its color and pulses between its strengths over its period; reduced motion
/// holds it still, between them.
/// </summary>
public sealed class SpriteAuraTests
{
    private static readonly SpriteAura _aura = new() { Color = "#59D8FF", StrengthMin = 0.3f, StrengthMax = 0.66f, PulsePeriodMs = 320 };

    [Fact]
    public void TheAura_PulsesBetweenItsStrengths_OverItsPeriod()
    {
        float[] strengths = [.. Enumerable.Range(0, 33).Select(step => _aura.StrengthAt(TimeSpan.FromMilliseconds(step * 10), still: false))];

        strengths.Should().AllSatisfy(strength => strength.Should().BeInRange(0.3f, 0.66f));
        strengths.Max().Should().BeApproximately(0.66f, 0.01f, "a quarter period in, at its strongest");
        strengths.Min().Should().BeApproximately(0.3f, 0.01f, "three quarters in, at its weakest");
        _aura.StrengthAt(TimeSpan.FromMilliseconds(320), still: false).Should().BeApproximately(_aura.StrengthAt(TimeSpan.Zero, still: false), 1e-4f, "it repeats every period");
    }

    [Fact]
    public void UnderReducedMotion_TheAuraHoldsStill_AndIsTintedWithItsColour()
    {
        float[] still = [.. Enumerable.Range(0, 10).Select(step => _aura.StrengthAt(TimeSpan.FromMilliseconds(step * 37), still: true))];

        still.Should().AllSatisfy(strength => strength.Should().BeApproximately(0.48f, 1e-6f, "held between its strengths"));
        _aura.Tint.Should().Be(new SKColor(0x59, 0xD8, 0xFF));
        (_aura with { Color = "glow" }).Tint.Should().Be(SKColors.White, "a color that can't be read falls back to white");
    }
}
