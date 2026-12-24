// <copyright file="DecodedAudio.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Decoding;

/// <summary>
/// Audio decoded in its file's own format: interleaved float at the file's rate and channel count.
/// </summary>
internal sealed class DecodedAudio
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DecodedAudio"/> class.
    /// </summary>
    /// <param name="samples">Interleaved float samples.</param>
    /// <param name="channels">The channel count.</param>
    /// <param name="sampleRate">The sample rate in hertz.</param>
    public DecodedAudio(float[] samples, int channels, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);

        Samples = samples;
        Channels = channels;
        SampleRate = sampleRate;
    }

    /// <summary>Gets the interleaved samples.</summary>
    public float[] Samples { get; }

    /// <summary>Gets the channel count.</summary>
    public int Channels { get; }

    /// <summary>Gets the sample rate in hertz.</summary>
    public int SampleRate { get; }

    /// <summary>Gets the number of frames.</summary>
    public int FrameCount => Samples.Length / Channels;
}
