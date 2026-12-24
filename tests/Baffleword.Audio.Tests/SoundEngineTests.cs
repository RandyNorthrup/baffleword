// <copyright file="SoundEngineTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using System.Diagnostics;
using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Engine;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Decode once, per-effect and global voice caps with priority stealing, cooldowns,
/// pitch by resampling, stoppable loops, each cue's gain, and plays that never block.
/// </summary>
public sealed class SoundEngineTests : IDisposable
{
    private const int OneSecond = MixFormat.SampleRate;
    private readonly TempDirectory _directory = new();
    private readonly CountingDecoder _decoder = new();
    private readonly ManualTimeProvider _clock = new();

    public SoundEngineTests()
    {
        TestSignals.WriteConstantStereo(_directory.File("long_a.wav"), OneSecond, 0.01f, 0.01f);
        TestSignals.WriteConstantStereo(_directory.File("long_b.wav"), OneSecond, 0.02f, 0.02f);
        TestSignals.WriteConstantStereo(_directory.File("long_c.wav"), OneSecond, 0.03f, 0.03f);
        TestSignals.WriteConstantStereo(_directory.File("short_loop.wav"), OneSecond / 10, 0.25f, 0.25f);
        float[] tone = TestSignals.Sine(OneSecond / 2, MixFormat.SampleRate, 1000.0, 0.5f);
        TestSignals.WriteWav16(_directory.File("tone_1k.wav"), tone, channels: 1, MixFormat.SampleRate);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void Preload_ThenManyPlays_DecodesEachFileExactlyOnce()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TileClick] = new(["long_a.wav", "long_b.wav"], MaxVoices: 0),
            [SoundEffect.WordValid] = new(["long_b.wav"], MaxVoices: 0),
            [SoundEffect.WordInvalid] = new(["long_c.wav"], MaxVoices: 0),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);

        player.Preload(_directory.Path);
        SoundEffect[] effects = [SoundEffect.TileClick, SoundEffect.WordValid, SoundEffect.WordInvalid];
        for (int i = 0; i < 200; i++)
        {
            player.Play(effects[i % effects.Length]);
            output.Render(64);
        }

        player.Preload(_directory.Path);

        _decoder.Count.Should().Be(3, "three distinct files are referenced");
        _decoder.PerFile.Values.Should().AllSatisfy(count => count.Should().Be(1));
    }

    [Fact]
    public void Play_BurstBeyondEffectCap_KeepsVoicesAtTheCapByStealingTheOldest()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TileClick] = new(["long_a.wav"], MaxVoices: 3),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        for (int i = 0; i < 10; i++)
        {
            player.Play(SoundEffect.TileClick);
            output.Render(32);
            output.Renderer.GetActiveVoiceCount((int)SoundEffect.TileClick).Should().BeLessThanOrEqualTo(3);
        }

        output.Renderer.GetActiveVoiceCount((int)SoundEffect.TileClick).Should().Be(3);
        output.Renderer.StolenVoiceCount.Should().Be(7);
        output.Renderer.PeakActiveVoiceCount.Should().Be(3);
    }

    [Fact]
    public void Play_BurstBeyondGlobalCap_NeverExceedsTheCapAndOnlyStealsLowerPriority()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["long_a.wav"], Priority: SoundPriority.Low, MaxVoices: 0),
            [SoundEffect.AchievementUnlock] = new(["long_b.wav"], Priority: SoundPriority.High, MaxVoices: 0),
        };
        var output = new OfflineAudioOutput(maxVoices: 4);
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        var low = new List<ISoundHandle>();
        for (int i = 0; i < 6; i++)
        {
            low.Add(player.PlayLoop(SoundEffect.TimerTick));
            output.Render(32);
            output.Renderer.ActiveVoiceCount.Should().BeLessThanOrEqualTo(4);
        }

        output.Renderer.RejectedVoiceCount.Should().Be(2, "equal priority never steals");
        low[4].IsPlaying.Should().BeFalse();
        low[5].IsPlaying.Should().BeFalse();

        player.Play(SoundEffect.AchievementUnlock);
        output.Render(32);
        player.Play(SoundEffect.AchievementUnlock);
        output.Render(AudioRenderer.StealFadeFrames + 64);

        output.Renderer.ActiveVoiceCount.Should().Be(4);
        output.Renderer.GetActiveVoiceCount((int)SoundEffect.AchievementUnlock).Should().Be(2);
        output.Renderer.GetActiveVoiceCount((int)SoundEffect.TimerTick).Should().Be(2);
        output.Renderer.StolenVoiceCount.Should().Be(2);
        low.Take(2).Should().AllSatisfy(h => h.IsPlaying.Should().BeFalse("the oldest low-priority voices are stolen"));
        low.Skip(2).Take(2).Should().AllSatisfy(h => h.IsPlaying.Should().BeTrue());
        output.Renderer.GetSoundingVoiceCount().Should().BeLessThanOrEqualTo(output.Renderer.VoicePoolSize);
        output.Renderer.PeakActiveVoiceCount.Should().Be(4);
    }

    [Fact]
    public void Play_WithinCooldown_IsIgnoredUntilTheCooldownPasses()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.ButtonHover] = new(["long_a.wav"], MaxVoices: 0, CooldownMs: 100),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        player.Play(SoundEffect.ButtonHover);
        player.Play(SoundEffect.ButtonHover);
        _clock.Advance(TimeSpan.FromMilliseconds(99));
        player.Play(SoundEffect.ButtonHover);
        output.Render(32);
        output.Renderer.GetActiveVoiceCount((int)SoundEffect.ButtonHover).Should().Be(1);

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        player.Play(SoundEffect.ButtonHover);
        output.Render(32);
        output.Renderer.GetActiveVoiceCount((int)SoundEffect.ButtonHover).Should().Be(2);
    }

    [Fact]
    public void PlayLoop_StopPlaybackWithFade_LoopsUntilStoppedThenFadesOutOverTheFade()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["short_loop.wav"]),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        ISoundHandle handle = player.PlayLoop(SoundEffect.TimerTick);
        float[] looping = OfflineRender.Channel(output.Render(OneSecond / 2), 0);
        handle.IsPlaying.Should().BeTrue();
        looping[^1].Should().BeApproximately(0.25f, 1e-4f, "the 100 ms clip is still looping after 500 ms");

        const int FadeFrames = OneSecond / 20;
        handle.StopPlayback(TimeSpan.FromMilliseconds(50));
        float[] stopping = OfflineRender.Channel(output.Render(OneSecond / 5), 0);

        int latency = AudioRenderer.LatencyFrames;
        stopping[latency].Should().BeApproximately(0.25f, 1e-4f, "the fade starts at full level");
        stopping[latency + (FadeFrames / 2)].Should().BeApproximately(0.125f, 0.001f, "half way through a linear fade");
        stopping.Skip(latency + FadeFrames).Should().AllSatisfy(s => s.Should().Be(0f), "the voice ends exactly at the end of the fade");
        handle.IsPlaying.Should().BeFalse();
        output.Renderer.GetSoundingVoiceCount().Should().Be(0);
    }

    [Theory]
    [InlineData(12.0, 2000.0, 0.25)]
    [InlineData(-12.0, 500.0, 1.0)]
    [InlineData(7.0, 1498.3, 0.3337)]
    public void Play_WithPitchOffset_ResamplesSoPitchAndDurationBothChange(double semitones, double expectedHz, double expectedSeconds)
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.WordValid] = new(["tone_1k.wav"]),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        player.Play(SoundEffect.WordValid, new SoundPlayOptions(PitchSemitones: (float)semitones));
        float[] left = OfflineRender.Channel(output.Render(OneSecond * 2), 0);

        (int first, int last) = SignalAnalysis.ActiveRange(left, 0.01f);
        double seconds = (last - first + 1) / (double)MixFormat.SampleRate;
        seconds.Should().BeApproximately(expectedSeconds, expectedSeconds * 0.02, "resampling changes duration (a time-stretch would not)");
        double hz = SignalAnalysis.DominantFrequency(left, first + 500, last - first - 1000, MixFormat.SampleRate);
        hz.Should().BeApproximately(expectedHz, expectedHz * 0.01, "resampling changes pitch");
    }

    [Fact]
    public void Play_WithPitchVariance_SpreadsRatiosWithinTheConfiguredRange()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TileClick] = new(["long_a.wav"], MaxVoices: 0, PitchVarianceSemitones: 1f),
        };
        var output = new OfflineAudioOutput(maxVoices: 40);
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        for (int i = 0; i < 30; i++)
        {
            player.Play(SoundEffect.TileClick);
        }

        output.Render(32);
        IReadOnlyList<double> ratios = output.Renderer.GetVoiceRatios((int)SoundEffect.TileClick);

        ratios.Should().HaveCount(30);
        ratios.Should().AllSatisfy(r => r.Should().BeInRange(Math.Pow(2, -1.0 / 12) - 1e-9, Math.Pow(2, 1.0 / 12) + 1e-9));
        ratios.Distinct().Count().Should().BeGreaterThan(20);
    }

    [Fact]
    public void Play_EffectWithAlternates_NeverRepeatsAnAlternateTwiceInARow()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TileClick] = new(["long_a.wav", "long_b.wav", "long_c.wav"]),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        // Each alternate is a constant level (1, 2 or 3 hundredths), so the output identifies it.
        var alternates = new List<int>();
        for (int i = 0; i < 40; i++)
        {
            player.Play(SoundEffect.TileClick);
            float[] left = OfflineRender.Channel(output.Render(AudioRenderer.StealFadeFrames + 400), 0);
            alternates.Add((int)MathF.Round(left[^1] * 100f));
        }

        alternates.Should().OnlyContain(level => level >= 1 && level <= 3);
        alternates.Zip(alternates.Skip(1)).Should().AllSatisfy(pair => pair.First.Should().NotBe(pair.Second));
        alternates.Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void Play_ACuesGain_SetsTheLevelItPlaysAt()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["short_loop.wav"]),
            [SoundEffect.DefuseUsed] = new(["short_loop.wav"], GainDb: -6.0206f),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);

        player.Play(SoundEffect.TimerTick);
        float plain = OfflineRender.Channel(output.Render(OneSecond / 20), 0)[^1];
        output.Render(OneSecond / 5);
        player.Play(SoundEffect.DefuseUsed);
        float trimmed = OfflineRender.Channel(output.Render(OneSecond / 20), 0)[^1];

        plain.Should().BeApproximately(0.25f, 1e-4f, "a cue without a gain plays its file as it is");
        trimmed.Should().BeApproximately(0.125f, 1e-4f, "a cue's -6 dB gain halves its level");
    }

    [Fact]
    public void Volume_AndMute_ApplyToVoicesAlreadyPlaying()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["short_loop.wav"]),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);
        player.PlayLoop(SoundEffect.TimerTick);
        output.Render(OneSecond / 10);

        player.Volume = 0.5f;
        float[] halved = OfflineRender.Channel(output.Render(OneSecond / 10), 0);
        player.IsMuted = true;
        float[] muted = OfflineRender.Channel(output.Render(OneSecond / 10), 0);

        halved[^1].Should().BeApproximately(0.125f, 1e-4f);
        muted[^1].Should().Be(0f);
    }

    [Fact]
    public void Play_DoesNotDecodeOrWaitForTheAudioThread()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.ButtonClick] = new(["long_a.wav"], MaxVoices: 0),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);
        int decodesAfterPreload = _decoder.Count;

        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            player.Play(SoundEffect.ButtonClick);
        }

        stopwatch.Stop();

        _decoder.Count.Should().Be(decodesAfterPreload);
        output.Renderer.HasPendingCommands.Should().BeTrue("plays are queued for the audio thread, not executed by the caller");
        output.Renderer.ActiveVoiceCount.Should().Be(0);
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        output.Render(32);
        output.Renderer.ActiveVoiceCount.Should().Be(output.Renderer.MaxVoices);
    }

    [Fact]
    public async Task Play_FromAnotherThreadWhileRendering_NeverBlocksOrThrows()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.ButtonClick] = new(["long_a.wav"], MaxVoices: 4, PitchVarianceSemitones: 0.5f),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);
        using var cancellation = new CancellationTokenSource();

        Task audioThread = Task.Run(
            () =>
            {
                float[] buffer = new float[480 * 2];
                while (!cancellation.IsCancellationRequested)
                {
                    output.Renderer.Render(buffer);
                }
            },
            TestContext.Current.CancellationToken);

        for (int i = 0; i < 20000; i++)
        {
            player.Play(SoundEffect.ButtonClick);
        }

        await cancellation.CancelAsync();
        await audioThread;

        output.Renderer.PeakActiveVoiceCount.Should().BeLessThanOrEqualTo(4);
    }

    [Fact]
    public void StopAll_FadesOutEveryVoice()
    {
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.TimerTick] = new(["short_loop.wav"], MaxVoices: 0),
        };
        var output = new OfflineAudioOutput();
        using SoundFlowSoundEffectPlayer player = CreatePlayer(output, table);
        player.Preload(_directory.Path);
        ISoundHandle first = player.PlayLoop(SoundEffect.TimerTick);
        ISoundHandle second = player.PlayLoop(SoundEffect.TimerTick);
        output.Render(480);

        player.StopAll();
        output.Render(OneSecond / 5);

        first.IsPlaying.Should().BeFalse();
        second.IsPlaying.Should().BeFalse();
        output.Renderer.GetSoundingVoiceCount().Should().Be(0);
    }

    private SoundFlowSoundEffectPlayer CreatePlayer(OfflineAudioOutput output, Dictionary<SoundEffect, SoundEffectDefinition> table)
    {
        return new SoundFlowSoundEffectPlayer(output, _decoder, table, _clock, new Random(7), NullLogger<SoundFlowSoundEffectPlayer>.Instance)
        {
            Volume = 1f,
        };
    }
}
