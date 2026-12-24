// <copyright file="FormatConversionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Engine;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using SoundFlow.Backends.MiniAudio.Enums;
using Xunit;

/// <summary>
/// A 44.1 kHz mono effect plays at its own speed and pitch on the 48 kHz stereo device.
/// </summary>
public sealed class FormatConversionTests : IDisposable
{
    private const int SourceRate = 44100;
    private const double ToneHz = 880.0;
    private const double ToneSeconds = 0.5;
    private const float ToneAmplitude = 0.5f;
    private const double Tolerance = 0.02;

    private readonly TempDirectory _directory = new();

    public FormatConversionTests()
    {
        float[] tone = TestSignals.Sine((int)(SourceRate * ToneSeconds), SourceRate, ToneHz, ToneAmplitude);
        TestSignals.WriteWav16(_directory.File("tone_44k_mono.wav"), tone, channels: 1, SourceRate);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void Play_44kHzMonoTone_RendersAtMixRateWithSourceDurationAndPitch()
    {
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output);
        player.Preload(_directory.Path);

        player.Play(SoundEffect.WordValid);
        float[] rendered = output.Render(MixFormat.SampleRate);

        AssertToneMatchesSource(rendered);
    }

    [Fact]
    public void Play_44kHzMonoTone_ReachesSoundFlowMasterMixerAtSourceDurationPitchAndLevel()
    {
        var log = new CapturingLogger<SoundFlowAudioDevice>();
        using var device = new SoundFlowAudioDevice(log, [MiniAudioBackend.Null], startPlayback: false);
        using SoundFlowSoundEffectPlayer player = CreatePlayer(device);
        player.Preload(_directory.Path);
        AudioHost.SkipUnlessNullBackendAvailable(device.IsAvailable, log.Text);
        device.IsAvailable.Should().BeTrue($"the null backend initializes without audio hardware; device log:{Environment.NewLine}{log.Text}");

        player.Play(SoundEffect.WordValid);
        float[] rendered = OfflineRender.Render(device, MixFormat.SampleRate);

        AssertToneMatchesSource(rendered);
        float[] left = OfflineRender.Channel(rendered, 0);
        left.Max().Should().BeApproximately(ToneAmplitude, ToneAmplitude * 0.02f, "SoundFlow's center pan law is canceled at the component and the master");
    }

    [Fact]
    public void FromDecoded_44kHzMono_ConvertsToStereoAt48kHzWithTheSameDuration()
    {
        DecodedAudio decoded = new AudioFileDecoder().Decode(_directory.File("tone_44k_mono.wav"));

        PcmClip clip = PcmClip.FromDecoded("tone", decoded);

        decoded.SampleRate.Should().Be(SourceRate);
        decoded.Channels.Should().Be(1);
        clip.FrameCount.Should().Be((int)(MixFormat.SampleRate * ToneSeconds));
        clip.Samples.Length.Should().Be(clip.FrameCount * 2);
    }

    private static void AssertToneMatchesSource(float[] rendered)
    {
        float[] left = OfflineRender.Channel(rendered, 0);
        float[] right = OfflineRender.Channel(rendered, 1);
        (int first, int last) = SignalAnalysis.ActiveRange(left, 0.01f);
        first.Should().BeGreaterThanOrEqualTo(0, "the tone must be audible");

        double duration = (last - first + 1) / (double)MixFormat.SampleRate;
        duration.Should().BeApproximately(ToneSeconds, ToneSeconds * Tolerance, "the effect keeps its own duration in the device format");

        double frequency = SignalAnalysis.DominantFrequency(left, first + 1000, last - first - 2000, MixFormat.SampleRate);
        frequency.Should().BeApproximately(ToneHz, ToneHz * Tolerance, "the effect keeps its own pitch in the device format");

        SignalAnalysis.Rms(right, first, last - first).Should().BeApproximately(
            SignalAnalysis.Rms(left, first, last - first), 1e-4, "mono plays equally on both channels");
    }

    private static SoundFlowSoundEffectPlayer CreatePlayer(IAudioOutput output)
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.WordValid] = new(["tone_44k_mono.wav"]),
        };

        return new SoundFlowSoundEffectPlayer(output, new AudioFileDecoder(), table, TimeProvider.System, new Random(1), NullLogger<SoundFlowSoundEffectPlayer>.Instance)
        {
            Volume = 1f,
        };
    }
}
