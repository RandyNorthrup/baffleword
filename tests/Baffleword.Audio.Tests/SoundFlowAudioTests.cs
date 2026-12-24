// <copyright file="SoundFlowAudioTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using SoundFlow.Backends.MiniAudio.Enums;
using Xunit;

public sealed class SoundFlowAudioTests
{
    [Fact]
    public void AudioDevice_NullBackendPlaying_RendersOnTheDeviceThread()
    {
        using var directory = new TempDirectory();
        TestSignals.WriteConstantStereo(directory.File("loop.wav"), 4800, 0.1f, 0.1f);
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["loop.wav"]),
        };
        var log = new CapturingLogger<SoundFlowAudioDevice>();
        using var device = new SoundFlowAudioDevice(log, [MiniAudioBackend.Null], startPlayback: true);
        using var sut = new SoundFlowSoundEffectPlayer(device, new AudioFileDecoder(), table, TimeProvider.System, new Random(2), NullLogger<SoundFlowSoundEffectPlayer>.Instance);
        sut.Preload(directory.Path);
        AudioHost.SkipUnlessNullBackendAvailable(device.IsAvailable, log.Text);

        ISoundHandle handle = sut.PlayLoop(SoundEffect.TimerTick);
        bool started = SpinWait.SpinUntil(() => device.Renderer.PeakActiveVoiceCount > 0, TimeSpan.FromSeconds(10));
        handle.StopPlayback(TimeSpan.Zero);
        bool stopped = SpinWait.SpinUntil(() => !handle.IsPlaying, TimeSpan.FromSeconds(10));

        started.Should().BeTrue($"the device callback drains the command queue and renders; device log:{Environment.NewLine}{log.Text}");
        stopped.Should().BeTrue("the stop command reaches the device thread");
    }

    [Fact]
    public void AudioDevice_BeforePlayback_IsNotAvailable()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);

        device.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void AudioDevice_Dispose_CanBeCalledMultipleTimes()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);

        device.Dispose();
        device.Dispose();

        device.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void SoundEffectPlayer_PlayWithoutPreload_DoesNotInitializeDevice()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowSoundEffectPlayer(device, NullLogger<SoundFlowSoundEffectPlayer>.Instance);

        sut.Play(SoundEffect.TileClick);

        device.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void SoundEffectPlayer_PreloadMissingDirectory_DoesNotThrow()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowSoundEffectPlayer(device, NullLogger<SoundFlowSoundEffectPlayer>.Instance);

        Action act = () => sut.Preload(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(2f, 1f)]
    public void SoundEffectPlayer_Volume_IsClamped(float value, float expected)
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowSoundEffectPlayer(device, NullLogger<SoundFlowSoundEffectPlayer>.Instance);

        sut.Volume = value;

        sut.Volume.Should().Be(expected);
    }

    [Fact]
    public void MusicPlayer_PlayingACueWhoseFileIsNotInTheBank_DoesNotInitializeDevice()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowMusicPlayer(device, NullLogger<SoundFlowMusicPlayer>.Instance);
        using var manifest = new MemoryStream("{ \"music\": [ { \"id\": \"Menu\", \"file\": \"Music/missing.ogg\" } ] }"u8.ToArray());
        sut.LoadTracks(AudioBank.Load(manifest, _ => null));

        sut.PlayTrack(MusicTrack.Menu);

        sut.IsPlaying.Should().BeFalse();
        device.IsAvailable.Should().BeFalse();
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(3f, 1f)]
    public void MusicPlayer_Volume_IsClamped(float value, float expected)
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowMusicPlayer(device, NullLogger<SoundFlowMusicPlayer>.Instance);

        sut.Volume = value;

        sut.Volume.Should().Be(expected);
    }

    [Fact]
    public void MusicPlayer_Mute_CanToggleBeforePlayback()
    {
        using var device = new SoundFlowAudioDevice(NullLogger<SoundFlowAudioDevice>.Instance);
        using var sut = new SoundFlowMusicPlayer(device, NullLogger<SoundFlowMusicPlayer>.Instance);

        sut.IsMuted = true;
        sut.IsMuted = false;

        sut.IsMuted.Should().BeFalse();
    }
}
