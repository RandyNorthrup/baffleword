// <copyright file="JpegHeader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Buffers.Binary;
using System.IO;
using Avalonia;

/// <summary>
/// Reads a JPEG file's pixel size from its frame header, without decoding it, so the look catalog can check a scene
/// painting quickly at start-up. It walks the marker segments from the start of the image to the first
/// start-of-frame segment (baseline, extended or progressive).
/// </summary>
public static class JpegHeader
{
    private const byte MarkerPrefix = 0xFF;
    private const byte StartOfImage = 0xD8;
    private const byte StartOfScan = 0xDA;
    private const byte EndOfImage = 0xD9;
    private const byte FirstRestart = 0xD0;
    private const byte LastRestart = 0xD7;
    private const byte Temporary = 0x01;
    private const byte DefineHuffmanTable = 0xC4;
    private const byte JpegExtension = 0xC8;
    private const byte DefineArithmeticCoding = 0xCC;
    private const byte FirstFrame = 0xC0;
    private const byte LastFrame = 0xCF;

    // The frame header after its length: sample precision (1 byte), then height and width (2 bytes each).
    private const int FrameFieldsLength = 5;
    private const int LengthFieldSize = 2;

    // A real JPEG reaches its frame header within its first few kilobytes (comments and color profiles come first).
    private const int MaxHeaderBytes = 1 << 20;

    /// <summary>
    /// Reads a JPEG file's pixel size.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="size">The pixel size when the file is a JPEG.</param>
    /// <returns><see langword="true"/> when the file starts a JPEG and has a valid frame header.</returns>
    public static bool TryRead(string path, out PixelSize size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        int length = (int)Math.Min(stream.Length, MaxHeaderBytes);
        byte[] head = new byte[length];
        int read = stream.ReadAtLeast(head, length, throwOnEndOfStream: false);
        return TryParse(head.AsSpan(0, read), out size);
    }

    /// <summary>
    /// Reads a JPEG's pixel size from its first bytes.
    /// </summary>
    /// <param name="data">The file's first bytes (enough to reach the frame header).</param>
    /// <param name="size">The pixel size when the bytes start a JPEG with a valid frame header.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    public static bool TryParse(ReadOnlySpan<byte> data, out PixelSize size)
    {
        size = default;
        if (data.Length < 4 || data[0] != MarkerPrefix || data[1] != StartOfImage)
        {
            return false;
        }

        int position = 2;
        while (position + 1 < data.Length)
        {
            if (data[position] != MarkerPrefix)
            {
                return false;
            }

            byte marker = data[position + 1];
            position += 2;
            if (marker == MarkerPrefix)
            {
                // Fill bytes: a marker may be preceded by any number of 0xFF.
                position--;
                continue;
            }

            if (marker is Temporary or (>= FirstRestart and <= LastRestart))
            {
                continue;
            }

            if (marker is StartOfScan or EndOfImage || position + LengthFieldSize > data.Length)
            {
                return false;
            }

            int segment = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position, LengthFieldSize));
            if (segment < LengthFieldSize)
            {
                return false;
            }

            if (IsStartOfFrame(marker))
            {
                if (segment < LengthFieldSize + FrameFieldsLength || position + LengthFieldSize + FrameFieldsLength > data.Length)
                {
                    return false;
                }

                int height = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position + LengthFieldSize + 1, 2));
                int width = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position + LengthFieldSize + 3, 2));
                if (width == 0 || height == 0)
                {
                    return false;
                }

                size = new PixelSize(width, height);
                return true;
            }

            position += segment;
        }

        return false;
    }

    private static bool IsStartOfFrame(byte marker) =>
        marker is >= FirstFrame and <= LastFrame and not DefineHuffmanTable and not JpegExtension and not DefineArithmeticCoding;
}
