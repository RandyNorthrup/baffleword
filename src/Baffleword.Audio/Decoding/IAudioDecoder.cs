// <copyright file="IAudioDecoder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Decoding;

/// <summary>
/// Decodes a whole audio file into memory.
/// </summary>
internal interface IAudioDecoder
{
    /// <summary>
    /// Decodes a file's bytes in their own sample rate and channel count.
    /// </summary>
    /// <param name="stream">The file's bytes, read from where the stream stands; the caller disposes it.</param>
    /// <param name="name">The file's name, whose extension gives its format.</param>
    /// <returns>The decoded audio.</returns>
    /// <exception cref="IOException">The bytes cannot be read.</exception>
    /// <exception cref="InvalidDataException">The file is corrupt or too long.</exception>
    /// <exception cref="NotSupportedException">The file format is not supported.</exception>
    DecodedAudio Decode(Stream stream, string name);
}
