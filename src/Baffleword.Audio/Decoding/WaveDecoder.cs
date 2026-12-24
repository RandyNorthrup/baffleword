// <copyright file="WaveDecoder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Decoding;

using System.Buffers.Binary;

/// <summary>
/// Decodes RIFF/WAVE files: integer PCM (8, 16, 24 and 32 bit) and IEEE float (32 and 64 bit),
/// including WAVE_FORMAT_EXTENSIBLE.
/// </summary>
internal static class WaveDecoder
{
    private const ushort FormatPcm = 1;
    private const ushort FormatFloat = 3;
    private const ushort FormatExtensible = 0xFFFE;
    private const int BasicFormatSize = 16;
    private const int ExtensibleFormatSize = 40;

    /// <summary>
    /// Decodes a whole WAV stream.
    /// </summary>
    /// <param name="stream">A seekable stream; it is not closed.</param>
    /// <param name="maxFrames">The longest accepted file in frames.</param>
    /// <returns>The decoded audio.</returns>
    public static DecodedAudio Decode(Stream stream, long maxFrames)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        if (ReadTag(reader) != "RIFF")
        {
            throw new InvalidDataException("Not a RIFF file.");
        }

        _ = reader.ReadUInt32();
        if (ReadTag(reader) != "WAVE")
        {
            throw new InvalidDataException("Not a WAVE file.");
        }

        WaveFormat? format = null;
        while (stream.Length - stream.Position >= 8)
        {
            string id = ReadTag(reader);
            long size = reader.ReadUInt32();
            long remaining = stream.Length - stream.Position;
            if (id == "fmt ")
            {
                format = ReadFormat(reader, size);
            }
            else if (id == "data")
            {
                if (format is null)
                {
                    throw new InvalidDataException("The data chunk precedes the format chunk.");
                }

                return ReadData(reader, format.Value, Math.Min(size, remaining), maxFrames);
            }
            else
            {
                stream.Seek(Math.Min(size, remaining), SeekOrigin.Current);
            }

            if ((size & 1) == 1 && stream.Position < stream.Length)
            {
                stream.Seek(1, SeekOrigin.Current);
            }
        }

        throw new InvalidDataException("The WAVE file has no data chunk.");
    }

    private static string ReadTag(BinaryReader reader)
    {
        byte[] tag = reader.ReadBytes(4);
        if (tag.Length != 4)
        {
            throw new InvalidDataException("Unexpected end of WAVE file.");
        }

        return System.Text.Encoding.ASCII.GetString(tag);
    }

    private static WaveFormat ReadFormat(BinaryReader reader, long size)
    {
        if (size < BasicFormatSize)
        {
            throw new InvalidDataException("The WAVE format chunk is too short.");
        }

        ushort tag = reader.ReadUInt16();
        ushort channels = reader.ReadUInt16();
        uint sampleRate = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        _ = reader.ReadUInt16();
        ushort bits = reader.ReadUInt16();
        long consumed = BasicFormatSize;

        if (tag == FormatExtensible && size >= ExtensibleFormatSize)
        {
            _ = reader.ReadUInt16();
            _ = reader.ReadUInt16();
            _ = reader.ReadUInt32();
            tag = reader.ReadUInt16();
            _ = reader.ReadBytes(14);
            consumed = ExtensibleFormatSize;
        }

        reader.BaseStream.Seek(size - consumed, SeekOrigin.Current);

        bool supported = (tag == FormatPcm && bits is 8 or 16 or 24 or 32) || (tag == FormatFloat && bits is 32 or 64);
        if (!supported || channels == 0 || sampleRate == 0 || sampleRate > 768000)
        {
            throw new NotSupportedException($"Unsupported WAVE encoding (format {tag}, {bits} bit, {channels} channels, {sampleRate} Hz).");
        }

        return new WaveFormat(tag == FormatFloat, channels, (int)sampleRate, bits / 8);
    }

    private static DecodedAudio ReadData(BinaryReader reader, WaveFormat format, long size, long maxFrames)
    {
        int frameBytes = format.BytesPerSample * format.Channels;
        long frames = size / frameBytes;
        if (frames > maxFrames)
        {
            throw new InvalidDataException("The WAVE file is too long.");
        }

        byte[] data = reader.ReadBytes((int)(frames * frameBytes));
        int count = data.Length / format.BytesPerSample;
        float[] samples = new float[count - (count % format.Channels)];
        ReadOnlySpan<byte> bytes = data;
        for (int i = 0; i < samples.Length; i++)
        {
            ReadOnlySpan<byte> s = bytes.Slice(i * format.BytesPerSample, format.BytesPerSample);
            samples[i] = (format.IsFloat, format.BytesPerSample) switch
            {
                (true, 4) => BinaryPrimitives.ReadSingleLittleEndian(s),
                (true, _) => (float)BinaryPrimitives.ReadDoubleLittleEndian(s),
                (false, 1) => (s[0] - 128) / 128f,
                (false, 2) => BinaryPrimitives.ReadInt16LittleEndian(s) / 32768f,
                (false, 3) => ((s[0] << 8) | (s[1] << 16) | (s[2] << 24)) / 2147483648f,
                _ => BinaryPrimitives.ReadInt32LittleEndian(s) / 2147483648f,
            };
        }

        return new DecodedAudio(samples, format.Channels, format.SampleRate);
    }

    private readonly record struct WaveFormat(bool IsFloat, int Channels, int SampleRate, int BytesPerSample);
}
