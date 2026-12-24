// <copyright file="TestSignals.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

using System.Buffers.Binary;

/// <summary>
/// Synthetic test fixtures, generated per test. They are never shipped.
/// </summary>
internal static class TestSignals
{
    // A mono sine tone.
    public static float[] Sine(int frames, int sampleRate, double frequency, float amplitude)
    {
        float[] samples = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            samples[i] = amplitude * (float)Math.Sin(2.0 * Math.PI * frequency * i / sampleRate);
        }

        return samples;
    }

    // Builds interleaved stereo frames from a per-frame function.
    public static float[] Stereo(int frames, Func<int, (float Left, float Right)> frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        float[] samples = new float[frames * 2];
        for (int i = 0; i < frames; i++)
        {
            (float left, float right) = frame(i);
            samples[i * 2] = left;
            samples[(i * 2) + 1] = right;
        }

        return samples;
    }

    // Writes a 16-bit PCM WAV file. Samples are quantized as round(x * 32768), so values of the
    // form k / 32768 survive the decode and the engine's 16-bit storage exactly.
    public static void WriteWav16(string path, float[] interleaved, int channels, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(interleaved);
        int dataBytes = interleaved.Length * 2;
        byte[] bytes = new byte[44 + dataBytes];
        Span<byte> span = bytes;
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], 36 + dataBytes);
        "WAVE"u8.CopyTo(span[8..]);
        "fmt "u8.CopyTo(span[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], (short)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], sampleRate * channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], (short)(channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 16);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], dataBytes);
        for (int i = 0; i < interleaved.Length; i++)
        {
            float scaled = MathF.Round(interleaved[i] * 32768f);
            short value = (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(span[(44 + (i * 2))..], value);
        }

        File.WriteAllBytes(path, bytes);
    }

    // Writes a 48 kHz stereo WAV whose every frame holds the same values.
    public static void WriteConstantStereo(string path, int frames, float left, float right)
    {
        WriteWav16(path, Stereo(frames, _ => (left, right)), 2, 48000);
    }
}
