// <copyright file="AudioFileDecoder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Decoding;

/// <summary>
/// Decodes Ogg Vorbis and WAV files by extension.
/// </summary>
internal sealed class AudioFileDecoder : IAudioDecoder
{
    /// <summary>The longest accepted file: 15 minutes at 48 kHz.</summary>
    public const long MaxFrames = 48000L * 60 * 15;

    /// <inheritdoc/>
    public DecodedAudio Decode(Stream stream, string name)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string extension = Path.GetExtension(name);
        if (extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase) || extension.Equals(".oga", StringComparison.OrdinalIgnoreCase))
        {
            return VorbisDecoder.Decode(stream, MaxFrames);
        }

        if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
        {
            return WaveDecoder.Decode(stream, MaxFrames);
        }

        throw new NotSupportedException($"Unsupported audio file type '{extension}'.");
    }

    /// <summary>
    /// Decodes a file on disk (the audio tools and tests; the game decodes from its packed bank).
    /// </summary>
    /// <param name="filePath">The file to decode.</param>
    /// <returns>The decoded audio.</returns>
    public DecodedAudio Decode(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        using FileStream stream = File.OpenRead(filePath);
        return Decode(stream, filePath);
    }
}
