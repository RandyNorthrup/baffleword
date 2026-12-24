// <copyright file="MusicEngineTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Engine;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Sample-accurate loops, equal-power crossfades over the set time, and ducking under stingers.
/// </summary>
public sealed class MusicEngineTests : IDisposable
{
    private const int Rate = MixFormat.SampleRate;
    private const int IndexedFrames = 20000;
    private const int LoopStart = 5000;
    private const int LoopEnd = 15000;
    private const float BedLevel = 0.5f;

    private static readonly int _latency = AudioRenderer.LatencyFrames;

    private readonly TempDirectory _directory = new();
    private readonly OfflineAudioOutput _output = new();

    public MusicEngineTests()
    {
        // Left channel encodes the source frame index: (i + 1) / 32768, exact in 16-bit storage.
        TestSignals.WriteWav16(_directory.File("indexed.wav"), TestSignals.Stereo(IndexedFrames, i => ((i + 1) / 32768f, 0f)), 2, Rate);
        TestSignals.WriteConstantStereo(_directory.File("bed_left.wav"), Rate, BedLevel, 0f);
        TestSignals.WriteConstantStereo(_directory.File("bed_right.wav"), Rate, 0f, BedLevel);
        TestSignals.WriteConstantStereo(_directory.File("stinger_right.wav"), Rate / 2, 0f, 0.25f);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Theory]
    [InlineData(441)]
    [InlineData(480)]
    [InlineData(1024)]
    [InlineData(4096)]
    public void PlayTrack_LoopRegion_WrapsAtTheExactFrameWithNoGapOrOverlap(int blockFrames)
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();

        music.PlayTrack(MusicTrack.Focus1, TimeSpan.Zero);
        float[] left = OfflineRender.Channel(_output.Render(40000, blockFrames), 0);

        // After the 10 ms click-guard fade-in, every output frame is the expected source frame.
        for (int t = AudioRenderer.MinMusicFadeFrames * 2; t < 40000 - _latency; t++)
        {
            int expected = t < LoopEnd ? t : LoopStart + ((t - LoopEnd) % (LoopEnd - LoopStart));
            int actual = (int)MathF.Round(left[t + _latency] * 32768f) - 1;
            if (actual != expected)
            {
                actual.Should().Be(expected, $"output frame {t} must read source frame {expected} (loop {LoopStart}-{LoopEnd}, block {blockFrames})");
            }
        }
    }

    [Fact]
    public void PlayTrack_SecondTrack_CrossfadesWithEqualPowerOverTheSetTime()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        const int CrossfadeFrames = Rate / 10;

        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        _output.Render(2000);
        music.PlayTrack(MusicTrack.Focus2, TimeSpan.FromMilliseconds(100));
        float[] rendered = _output.Render(CrossfadeFrames + 4000);
        float[] left = OfflineRender.Channel(rendered, 0);
        float[] right = OfflineRender.Channel(rendered, 1);

        int start = _latency;
        for (int k = 0; k < CrossfadeFrames + 2000; k++)
        {
            double outgoing = left[start + k] / BedLevel;
            double incoming = right[start + k] / BedLevel;
            ((outgoing * outgoing) + (incoming * incoming)).Should().BeApproximately(1.0, 1e-3, $"power is constant at crossfade frame {k}");
        }

        ((double)left[start + (CrossfadeFrames / 2)] / BedLevel).Should().BeApproximately(Math.Sqrt(0.5), 1e-3, "equal-power midpoint");
        ((double)right[start + (CrossfadeFrames / 2)] / BedLevel).Should().BeApproximately(Math.Sqrt(0.5), 1e-3, "equal-power midpoint");
        ((double)right[start + CrossfadeFrames - 1] / BedLevel).Should().BeApproximately(1.0, 1e-6, "the fade completes at the set time");
        left[start + CrossfadeFrames - 2].Should().BeGreaterThan(0f, "the outgoing track lasts the whole crossfade");
        left.Skip(start + CrossfadeFrames).Should().AllSatisfy(s => s.Should().Be(0f), "the outgoing track stops at the end of the crossfade");
        _output.Renderer.IsMusicActive.Should().BeTrue();
    }

    [Fact]
    public void PlayTrack_WithoutDuration_UsesTheConfiguredCrossfade()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.CrossfadeDuration = TimeSpan.FromMilliseconds(250);

        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        _output.Render(2000);
        music.PlayTrack(MusicTrack.Focus2);
        float[] right = OfflineRender.Channel(_output.Render(Rate), 1);

        int crossfade = Rate / 4;
        ((double)right[_latency + (crossfade / 2)] / BedLevel).Should().BeApproximately(Math.Sqrt(0.5), 1e-3);
        ((double)right[_latency + crossfade] / BedLevel).Should().BeApproximately(1.0, 1e-6);
    }

    [Fact]
    public void SoundEffectStinger_DucksTheMusicBedByTheConfiguredDepthThenRecovers()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.DuckingDb = -10f;
        music.DuckAttack = TimeSpan.FromMilliseconds(50);
        music.DuckRelease = TimeSpan.FromMilliseconds(200);
        using SoundFlowSoundEffectPlayer effects = CreateEffectPlayer();
        effects.Preload(_directory.Path);
        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        _output.Render(Rate / 5);

        effects.Play(SoundEffect.RoundStart);
        float[] left = OfflineRender.Channel(_output.Render(Rate), 0);

        AssertDucked(left, attackFrames: Rate / 20, stingerFrames: Rate / 2, releaseFrames: Rate / 5, depthDb: -10f);
    }

    [Fact]
    public void MusicStinger_DucksTheMusicBedWhileItPlays()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.DuckingDb = -12f;
        music.DuckAttack = TimeSpan.FromMilliseconds(50);
        music.DuckRelease = TimeSpan.FromMilliseconds(200);
        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        _output.Render(Rate / 5);

        music.PlayStinger(MusicTrack.NewHighScore);
        float[] rendered = _output.Render(Rate);
        float[] left = OfflineRender.Channel(rendered, 0);
        float[] right = OfflineRender.Channel(rendered, 1);

        AssertDucked(left, attackFrames: Rate / 20, stingerFrames: Rate / 2, releaseFrames: Rate / 5, depthDb: -12f);
        right[_latency + 100].Should().BeApproximately(0.25f, 1e-4f, "the stinger itself is not ducked");
    }

    [Fact]
    public void IsMuted_HoldsThePlaybackPositionAndResumesFromIt()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.PlayTrack(MusicTrack.Focus1, TimeSpan.Zero);
        float[] before = OfflineRender.Channel(_output.Render(3000), 0);
        int positionAtMute = (int)MathF.Round(before[^1] * 32768f) - 1;

        music.IsMuted = true;
        float[] muted = OfflineRender.Channel(_output.Render(4000), 0);
        music.IsMuted = false;
        float[] after = OfflineRender.Channel(_output.Render(3000), 0);

        muted.Skip(2000).Should().AllSatisfy(s => s.Should().Be(0f));
        int resumedAt = (int)MathF.Round(after[^1] * 32768f) - 1;

        // Held: 3000 frames after unmuting plus the 20 ms mute ramp. Not held would add the 4000 muted frames.
        (resumedAt - positionAtMute).Should().BeInRange(3000, 3000 + 1500, "the muted frames did not advance the track");
        music.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void PlayTrack_SameTrackAgain_DoesNotRestartIt()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.PlayTrack(MusicTrack.Focus1, TimeSpan.Zero);
        _output.Render(3000);

        music.PlayTrack(MusicTrack.Focus1);
        float[] left = OfflineRender.Channel(_output.Render(1000), 0);

        ((int)MathF.Round(left[^1] * 32768f) - 1).Should().Be(4000 - _latency - 1);
        music.CurrentTrack.Should().Be(MusicTrack.Focus1);
    }

    [Fact]
    public void StopMusic_FadesOutAndClearsTheCurrentTrack()
    {
        using SoundFlowMusicPlayer music = CreateMusicPlayer();
        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        _output.Render(2000);

        music.StopMusic(TimeSpan.FromMilliseconds(100));
        float[] left = OfflineRender.Channel(_output.Render(Rate / 2), 0);

        left.Skip(_latency + (Rate / 10)).Should().AllSatisfy(s => s.Should().Be(0f));
        music.CurrentTrack.Should().BeNull();
        music.IsPlaying.Should().BeFalse();
    }

    [Fact]
    public void PlayTrack_DecodesOnABackgroundThreadWithoutBlockingTheCaller()
    {
        using var gate = new ManualResetEventSlim();
        var decoder = new GatedDecoder(gate);
        using var music = new SoundFlowMusicPlayer(_output, decoder, Table(), static load => Task.Run(load), NullLogger<SoundFlowMusicPlayer>.Instance)
        {
            Volume = 1f,
        };
        music.LoadTracks(_directory.Path);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        music.PlayTrack(MusicTrack.Menu, TimeSpan.Zero);
        stopwatch.Stop();

        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(500), "the caller never waits for the decode");
        music.IsPlaying.Should().BeTrue("a loading track counts as playing");
        gate.Set();

        bool started = SpinWait.SpinUntil(
            () =>
            {
                _output.Render(480);
                return _output.Renderer.IsMusicActive;
            },
            TimeSpan.FromSeconds(10));
        started.Should().BeTrue();
    }

    private static Dictionary<MusicTrack, MusicTrackDefinition> Table() => new()
    {
        [MusicTrack.Menu] = new("bed_left.wav", 0, Rate),
        [MusicTrack.Focus1] = new("indexed.wav", LoopStart, LoopEnd),
        [MusicTrack.Focus2] = new("bed_right.wav", 0, Rate),
        [MusicTrack.NewHighScore] = new("stinger_right.wav", 0, 0, IsStinger: true),
    };

    private static void AssertDucked(float[] left, int attackFrames, int stingerFrames, int releaseFrames, float depthDb)
    {
        float ducked = BedLevel * Decibels.ToGain(depthDb);
        int start = _latency;
        left[start - 1].Should().BeApproximately(BedLevel, 1e-4f, "full level before the stinger");
        left[start + (attackFrames / 2)].Should().BeApproximately(BedLevel * Decibels.ToGain(depthDb / 2), 0.005f, "the attack ramps in decibels");
        for (int t = start + attackFrames + 1; t < start + stingerFrames; t++)
        {
            if (Math.Abs(left[t] - ducked) > 1e-4f)
            {
                left[t].Should().BeApproximately(ducked, 1e-4f, $"frame {t - start} is inside the stinger");
            }
        }

        int stingerEnd = start + stingerFrames + AudioRenderer.MaxBlockFrames;
        left[stingerEnd + releaseFrames + 10].Should().BeApproximately(BedLevel, 1e-4f, "the bed recovers after the release");
    }

    private SoundFlowMusicPlayer CreateMusicPlayer()
    {
        var music = new SoundFlowMusicPlayer(_output, new AudioFileDecoder(), Table(), static load => Task.FromResult(load()), NullLogger<SoundFlowMusicPlayer>.Instance)
        {
            Volume = 1f,
        };
        music.LoadTracks(_directory.Path);
        return music;
    }

    private SoundFlowSoundEffectPlayer CreateEffectPlayer()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.RoundStart] = new(["stinger_right.wav"], Priority: SoundPriority.High, DucksMusic: true),
        };

        return new SoundFlowSoundEffectPlayer(_output, new AudioFileDecoder(), table, TimeProvider.System, new Random(3), NullLogger<SoundFlowSoundEffectPlayer>.Instance)
        {
            Volume = 1f,
        };
    }

    private sealed class GatedDecoder(ManualResetEventSlim gate) : IAudioDecoder
    {
        private readonly AudioFileDecoder _inner = new();

        public DecodedAudio Decode(Stream stream, string name)
        {
            gate.Wait(TimeSpan.FromSeconds(10));
            return _inner.Decode(stream, name);
        }
    }
}
