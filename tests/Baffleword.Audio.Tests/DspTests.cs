// <copyright file="DspTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using System.Buffers.Binary;
using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Engine;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The master limiter, the decoders and the offline resampler.
/// </summary>
public sealed class DspTests
{
    private static readonly float _ceiling = Decibels.ToGain(-1f);

    [Fact]
    public void PeakLimiter_LoudInput_NeverExceedsTheCeiling()
    {
        var limiter = new PeakLimiter(ceilingDb: -1f, releaseMilliseconds: 60f);
        float[] signal = TestSignals.Stereo(48000, i => (2.5f * MathF.Sin(i * 0.05f), -1.7f * MathF.Sin(i * 0.031f)));

        limiter.Process(signal);

        signal.Max(s => Math.Abs(s)).Should().BeLessThanOrEqualTo(_ceiling * 1.0001f);
    }

    [Fact]
    public void PeakLimiter_QuietInput_PassesUnchangedAfterTheLookahead()
    {
        var limiter = new PeakLimiter(ceilingDb: -1f, releaseMilliseconds: 60f);
        float[] source = TestSignals.Stereo(4800, i => (0.8f * MathF.Sin(i * 0.05f), 0.5f * MathF.Cos(i * 0.02f)));
        float[] processed = (float[])source.Clone();

        limiter.Process(processed);

        int delay = PeakLimiter.LookaheadFrames * 2;
        processed.Skip(delay).Should().Equal(source.Take(source.Length - delay), "audio below the ceiling is only delayed");
    }

    [Fact]
    public void Renderer_ManyLoudVoices_SumWithoutClipping()
    {
        using var directory = new TempDirectory();
        TestSignals.WriteConstantStereo(directory.File("loud.wav"), 4800, 0.8f, -0.8f);
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.RoundStart] = new(["loud.wav"], MaxVoices: 0),
        };
        var output = new OfflineAudioOutput();
        using var player = new SoundFlowSoundEffectPlayer(output, new AudioFileDecoder(), table, TimeProvider.System, new Random(5), NullLogger<SoundFlowSoundEffectPlayer>.Instance)
        {
            Volume = 1f,
        };
        player.Preload(directory.Path);

        for (int i = 0; i < 8; i++)
        {
            player.Play(SoundEffect.RoundStart);
        }

        float[] rendered = output.Render(4800);

        rendered.Max(s => Math.Abs(s)).Should().BeLessThanOrEqualTo(_ceiling * 1.0001f, "eight voices at 0.8 sum to 6.4 before the master limiter");
        rendered[^2].Should().BeGreaterThan(0.85f, "the limiter holds the left sum just under the ceiling");
        rendered[^1].Should().BeLessThan(-0.85f, "the limiter holds the right sum just under the ceiling");
    }

    [Theory]
    [InlineData(24, false)]
    [InlineData(32, true)]
    [InlineData(8, false)]
    public void WaveDecoder_ReadsIntegerAndFloatPcm(int bits, bool isFloat)
    {
        using var directory = new TempDirectory();
        string path = directory.File("format.wav");
        float[] values = [0.5f, -0.25f, 0.125f, -0.75f];
        WriteWav(path, values, bits, isFloat);

        DecodedAudio audio = new AudioFileDecoder().Decode(path);

        audio.Channels.Should().Be(2);
        audio.SampleRate.Should().Be(44100);
        audio.Samples.Should().HaveCount(values.Length);
        float tolerance = bits == 8 ? 1f / 64 : 1e-6f;
        for (int i = 0; i < values.Length; i++)
        {
            audio.Samples[i].Should().BeApproximately(values[i], tolerance);
        }
    }

    [Fact]
    public void WaveDecoder_ReadsAnExtensibleFile_PastChunksItDoesntKnow()
    {
        byte[] file = Wave(("LIST", [1, 2, 3]), ("fmt ", Format(0xFFFE, 1, 48000, 16, subformat: 1)), ("data", [0x00, 0x40, 0x00, 0xC0]));

        DecodedAudio audio = Decode(file);

        (audio.Channels, audio.SampleRate).Should().Be((1, 48000));
        audio.Samples.Should().Equal(0.5f, -0.5f);
    }

    [Fact]
    public void WaveDecoder_ReadsDoubles_AndThirtyTwoBitIntegers()
    {
        Decode(Wave(("fmt ", Format(3, 1, 44100, 64)), ("data", BitConverter.GetBytes(0.25)))).Samples.Should().Equal(0.25f);
        Decode(Wave(("fmt ", Format(1, 1, 44100, 32)), ("data", BitConverter.GetBytes(int.MinValue / 2)))).Samples.Should().Equal(-0.5f);
    }

    [Fact]
    public void WaveDecoder_RefusesABrokenFile_WithAReason()
    {
        (byte[] File, string Reason)[] broken =
        [
            ("RIFX\0\0\0\0WAVE"u8.ToArray(), "Not a RIFF file."),
            ("RIFF\0\0\0\0AVI "u8.ToArray(), "Not a WAVE file."),
            ("RI"u8.ToArray(), "Unexpected end of WAVE file."),
            (Wave(("data", [0, 0])), "The data chunk precedes the format chunk."),
            (Wave(("fmt ", [1, 0, 1, 0])), "The WAVE format chunk is too short."),
            (Wave(("fmt ", Format(1, 1, 44100, 16))), "The WAVE file has no data chunk."),
            (Wave(("fmt ", Format(1, 1, 44100, 16)), ("data", new byte[64])), "The WAVE file is too long."),
        ];

        foreach ((byte[] file, string reason) in broken)
        {
            Action act = () => Decode(file, maxFrames: 16);
            act.Should().Throw<InvalidDataException>().WithMessage(reason);
        }
    }

    [Theory]
    [InlineData(2, 1, 44100, 16)]
    [InlineData(1, 1, 44100, 12)]
    [InlineData(3, 1, 44100, 16)]
    [InlineData(1, 0, 44100, 16)]
    [InlineData(1, 1, 0, 16)]
    [InlineData(1, 1, 768001, 16)]
    public void WaveDecoder_RefusesAnEncodingItDoesntPlay(int tag, int channels, int sampleRate, int bits)
    {
        Action act = () => Decode(Wave(("fmt ", Format(tag, channels, sampleRate, bits)), ("data", new byte[16])));

        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Decoder_UnsupportedExtension_Throws()
    {
        using var directory = new TempDirectory();
        string path = directory.File("sound.mp3");
        File.WriteAllBytes(path, [1, 2, 3]);

        Action act = () => new AudioFileDecoder().Decode(path);

        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Preload_CorruptFile_IsSkippedWithoutThrowing()
    {
        using var directory = new TempDirectory();
        File.WriteAllBytes(directory.File("broken.wav"), [0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0]);
        var table = new Dictionary<SoundEffect, SoundEffectDefinition>
        {
            [SoundEffect.ButtonClick] = new(["broken.wav"]),
        };
        var output = new OfflineAudioOutput();
        using var player = new SoundFlowSoundEffectPlayer(output, new AudioFileDecoder(), table, TimeProvider.System, new Random(5), NullLogger<SoundFlowSoundEffectPlayer>.Instance);

        Action act = () => player.Preload(directory.Path);
        act.Should().NotThrow();
        player.Play(SoundEffect.ButtonClick);

        output.Renderer.HasPendingCommands.Should().BeFalse("an effect that failed to decode never plays");
    }

    [Fact]
    public void SampleRateConverter_DownsamplingTone_KeepsDurationAndPitch()
    {
        float[] tone = TestSignals.Sine(96000, 96000, 1500.0, 0.5f);

        float[] converted = SampleRateConverter.Convert(tone, 1, 96000, 48000);

        converted.Should().HaveCount(48000);
        SignalAnalysis.DominantFrequency(converted, 4000, 32768, 48000).Should().BeApproximately(1500.0, 1.0);
    }

    private static DecodedAudio Decode(byte[] file, long maxFrames = 1000)
    {
        using var stream = new MemoryStream(file);
        return WaveDecoder.Decode(stream, maxFrames);
    }

    // A RIFF file of the chunks given, each padded to an even length as the format asks.
    private static byte[] Wave(params (string Id, byte[] Body)[] chunks)
    {
        using var file = new MemoryStream();
        file.Write("RIFF\0\0\0\0WAVE"u8);
        foreach ((string id, byte[] body) in chunks)
        {
            file.Write(System.Text.Encoding.ASCII.GetBytes(id));
            file.Write(BitConverter.GetBytes(body.Length));
            file.Write(body);
            file.Write(new byte[body.Length % 2]);
        }

        return file.ToArray();
    }

    private static byte[] Format(int tag, int channels, int sampleRate, int bits, int? subformat = null)
    {
        byte[] format = new byte[subformat is null ? 16 : 40];
        Span<byte> span = format;
        BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], sampleRate);
        BinaryPrimitives.WriteUInt16LittleEndian(span[14..], (ushort)bits);
        if (subformat is { } known)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[24..], (ushort)known);
        }

        return format;
    }

    private static void WriteWav(string path, float[] values, int bits, bool isFloat)
    {
        int bytesPerSample = bits / 8;
        int dataBytes = values.Length * bytesPerSample;
        byte[] bytes = new byte[44 + dataBytes];
        Span<byte> span = bytes;
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], 36 + dataBytes);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], (short)(isFloat ? 3 : 1));
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], 2);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], 44100);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], 44100 * 2 * bytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], (short)(2 * bytesPerSample));
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], (short)bits);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], dataBytes);
        for (int i = 0; i < values.Length; i++)
        {
            Span<byte> sample = span.Slice(44 + (i * bytesPerSample), bytesPerSample);
            if (isFloat)
            {
                BinaryPrimitives.WriteSingleLittleEndian(sample, values[i]);
            }
            else if (bits == 8)
            {
                sample[0] = (byte)Math.Clamp((int)MathF.Round((values[i] * 128f) + 128f), 0, 255);
            }
            else
            {
                int value = (int)MathF.Round(values[i] * 8388608f);
                sample[0] = (byte)value;
                sample[1] = (byte)(value >> 8);
                sample[2] = (byte)(value >> 16);
            }
        }

        File.WriteAllBytes(path, bytes);
    }
}
