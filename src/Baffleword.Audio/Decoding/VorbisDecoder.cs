// <copyright file="VorbisDecoder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Decoding;

using NVorbis;

/// <summary>
/// Decodes Ogg Vorbis with NVorbis, sample-exact.
/// </summary>
/// <remarks>
/// The final page's granule position is the stream length. NVorbis reports it as
/// <see cref="VorbisReader.TotalSamples"/> but, for some streams, still returns the whole last
/// block; decoding stops at that length so loop points and durations stay exact.
/// </remarks>
internal static class VorbisDecoder
{
    private const int ReadFrames = 8192;

    /// <summary>
    /// Decodes a whole Ogg Vorbis stream.
    /// </summary>
    /// <param name="stream">The stream; it is not closed.</param>
    /// <param name="maxFrames">The longest accepted stream in frames.</param>
    /// <returns>The decoded audio.</returns>
    public static DecodedAudio Decode(Stream stream, long maxFrames)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var reader = new VorbisReader(stream, closeOnDispose: false);
        int channels = reader.Channels;
        int sampleRate = reader.SampleRate;
        if (channels <= 0 || sampleRate <= 0)
        {
            throw new InvalidDataException("The Vorbis stream has no audio.");
        }

        long expectedFrames = Math.Max(0, reader.TotalSamples);
        if (expectedFrames > maxFrames)
        {
            throw new InvalidDataException("The Vorbis stream is too long.");
        }

        bool lengthKnown = expectedFrames > 0;
        float[] samples = new float[expectedFrames * channels];
        float[] chunk = new float[ReadFrames * channels];
        int written = 0;
        int read;
        while ((!lengthKnown || written < samples.Length) && (read = reader.ReadSamples(chunk, 0, chunk.Length)) > 0)
        {
            if (lengthKnown)
            {
                // Never past the end granule.
                read = Math.Min(read, samples.Length - written);
            }
            else if (written + read > samples.Length)
            {
                // No length in the stream: grow, within the length limit.
                if ((long)(written + read) > maxFrames * channels)
                {
                    throw new InvalidDataException("The Vorbis stream is too long.");
                }

                Array.Resize(ref samples, Math.Max(written + read, Math.Max(chunk.Length, samples.Length * 2)));
            }

            Array.Copy(chunk, 0, samples, written, read);
            written += read;
        }

        if (written != samples.Length)
        {
            Array.Resize(ref samples, written - (written % channels));
        }

        return new DecodedAudio(samples, channels, sampleRate);
    }
}
