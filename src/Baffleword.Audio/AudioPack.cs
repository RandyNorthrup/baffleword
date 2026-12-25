// <copyright file="AudioPack.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using System.Collections.Frozen;
using System.Text;

/// <summary>
/// Sounds and music held together in one file. Their license lets them be part of the game but not be passed on as
/// separate audio files, so neither the game nor its source carries them as such (<c>tools/audio/pack_audio.py</c>).
/// </summary>
/// <remarks>
/// The file is the text <c>BWAP</c>, the number of entries, then each entry as its name and length, then the entries'
/// bytes in the same order. Numbers are 32-bit little-endian; a name is its UTF-8 length and bytes.
/// </remarks>
public sealed class AudioPack
{
    private const string Signature = "BWAP";
    private const int LongestName = 200;
    private const int MostEntries = 10_000;

    private readonly byte[] _data;
    private readonly FrozenDictionary<string, (int Offset, int Length)> _entries;

    private AudioPack(byte[] data, FrozenDictionary<string, (int Offset, int Length)> entries)
    {
        _data = data;
        _entries = entries;
        Files = [.. entries.Keys.Order(StringComparer.Ordinal)];
    }

    /// <summary>Gets the names of the files in the pack, such as <c>Sounds/coin_tile.ogg</c>, in ordinal order.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>Reads a pack.</summary>
    /// <param name="stream">The pack, from its first byte.</param>
    /// <returns>The pack.</returns>
    /// <exception cref="InvalidDataException">The stream is not a whole pack.</exception>
    public static AudioPack Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        byte[] data = copy.ToArray();
        copy.Position = 0;
        using var reader = new BinaryReader(copy, Encoding.UTF8);
        try
        {
            if (Encoding.ASCII.GetString(reader.ReadBytes(Signature.Length)) != Signature)
            {
                throw new InvalidDataException("The audio pack doesn't start with its signature.");
            }

            var sizes = new (string Name, int Length)[Limited(reader.ReadInt32(), MostEntries)];
            for (int i = 0; i < sizes.Length; i++)
            {
                string name = Encoding.UTF8.GetString(reader.ReadBytes(Limited(reader.ReadInt32(), LongestName)));
                sizes[i] = (name, Limited(reader.ReadInt32(), data.Length));
            }

            var entries = new Dictionary<string, (int Offset, int Length)>(StringComparer.Ordinal);
            int offset = (int)copy.Position;
            foreach ((string name, int length) in sizes)
            {
                if (length > data.Length - offset || !entries.TryAdd(name, (offset, length)))
                {
                    throw new InvalidDataException($"The audio pack is cut short or names '{name}' twice.");
                }

                offset += length;
            }

            return offset == data.Length
                ? new AudioPack(data, entries.ToFrozenDictionary(StringComparer.Ordinal))
                : throw new InvalidDataException("The audio pack has bytes that belong to no entry.");
        }
        catch (EndOfStreamException e)
        {
            throw new InvalidDataException("The audio pack is cut short.", e);
        }
    }

    /// <summary>Opens a file of the pack.</summary>
    /// <param name="file">The file's name, as <see cref="Files"/> gives it.</param>
    /// <returns>The file's bytes, or <see langword="null"/> when the pack doesn't have it.</returns>
    public Stream? Open(string file) =>
        _entries.TryGetValue(file, out (int Offset, int Length) entry)
            ? new MemoryStream(_data, entry.Offset, entry.Length, writable: false)
            : null;

    private static int Limited(int value, int most) =>
        value >= 0 && value <= most ? value : throw new InvalidDataException("The audio pack's index is damaged.");
}
