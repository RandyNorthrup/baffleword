// <copyright file="PcmClip.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

using Baffleword.Audio.Decoding;

/// <summary>
/// Decoded audio held in memory in the mix format: 48 kHz, interleaved stereo, 16-bit.
/// </summary>
/// <remarks>
/// 16-bit storage halves the memory of long music tracks; every asset is mastered with
/// peaks at or below -1 dBFS, so there is no headroom loss.
/// </remarks>
internal sealed class PcmClip
{
    /// <summary>Scale from stored 16-bit samples to float.</summary>
    public const float SampleToFloat = 1f / 32768f;

    /// <summary>
    /// Initializes a new instance of the <see cref="PcmClip"/> class.
    /// </summary>
    /// <param name="name">A name for diagnostics.</param>
    /// <param name="samples">Interleaved stereo 16-bit samples at 48 kHz.</param>
    public PcmClip(string name, short[] samples)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Length % MixFormat.Channels != 0)
        {
            throw new ArgumentException("Samples must hold whole stereo frames.", nameof(samples));
        }

        Name = name;
        Samples = samples;
        FrameCount = samples.Length / MixFormat.Channels;
    }

    /// <summary>Gets the clip name.</summary>
    public string Name { get; }

    /// <summary>Gets the interleaved stereo samples.</summary>
    public short[] Samples { get; }

    /// <summary>Gets the number of stereo frames.</summary>
    public int FrameCount { get; }

    /// <summary>
    /// Converts decoded audio of any rate and channel count to the mix format.
    /// </summary>
    /// <param name="name">A name for diagnostics.</param>
    /// <param name="audio">The decoded audio.</param>
    /// <returns>The clip in the mix format.</returns>
    public static PcmClip FromDecoded(string name, DecodedAudio audio)
    {
        ArgumentNullException.ThrowIfNull(audio);

        float[] stereo = ToStereo(audio.Samples, audio.Channels);
        float[] atMixRate = SampleRateConverter.Convert(stereo, MixFormat.Channels, audio.SampleRate, MixFormat.SampleRate);
        return FromStereo(name, atMixRate);
    }

    /// <summary>
    /// Quantizes interleaved stereo float samples at 48 kHz into a clip.
    /// </summary>
    /// <param name="name">A name for diagnostics.</param>
    /// <param name="interleaved">Interleaved stereo float samples at 48 kHz.</param>
    /// <returns>The clip.</returns>
    public static PcmClip FromStereo(string name, ReadOnlySpan<float> interleaved)
    {
        short[] samples = new short[interleaved.Length - (interleaved.Length % MixFormat.Channels)];
        for (int i = 0; i < samples.Length; i++)
        {
            float scaled = MathF.Round(interleaved[i] * 32768f);
            samples[i] = (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
        }

        return new PcmClip(name, samples);
    }

    private static float[] ToStereo(float[] samples, int channels)
    {
        if (channels == MixFormat.Channels)
        {
            return samples;
        }

        int frames = samples.Length / channels;
        float[] stereo = new float[frames * MixFormat.Channels];
        for (int frame = 0; frame < frames; frame++)
        {
            int source = frame * channels;
            float left = samples[source];

            // Mono plays at full level on both sides; multichannel keeps its front pair.
            float right = channels == 1 ? left : samples[source + 1];
            stereo[frame * 2] = left;
            stereo[(frame * 2) + 1] = right;
        }

        return stereo;
    }
}
