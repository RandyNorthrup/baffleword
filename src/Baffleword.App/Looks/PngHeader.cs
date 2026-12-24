// <copyright file="PngHeader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Buffers.Binary;
using System.IO;
using Avalonia;

/// <summary>
/// Reads a PNG file's pixel size from its signature and header chunk, without decoding it, so the look catalog can
/// check every image quickly at start-up.
/// </summary>
public static class PngHeader
{
    private const int SignatureLength = 8;
    private const int HeaderEnd = 24;
    private const int ChunkTypeOffset = 12;
    private const int WidthOffset = 16;
    private const int HeightOffset = 20;

    private static readonly byte[] _signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] _headerType = "IHDR"u8.ToArray();

    /// <summary>
    /// Reads a PNG file's pixel size.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="size">The pixel size when the file is a PNG.</param>
    /// <returns><see langword="true"/> when the file starts with a PNG signature and a valid header.</returns>
    public static bool TryRead(string path, out PixelSize size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        size = default;
        Span<byte> head = stackalloc byte[HeaderEnd];
        using (FileStream stream = File.OpenRead(path))
        {
            if (stream.ReadAtLeast(head, HeaderEnd, throwOnEndOfStream: false) < HeaderEnd)
            {
                return false;
            }
        }

        return TryParse(head, out size);
    }

    /// <summary>
    /// Reads a PNG's pixel size from its first 24 bytes.
    /// </summary>
    /// <param name="head">The file's first bytes.</param>
    /// <param name="size">The pixel size when the bytes start a PNG.</param>
    /// <returns><see langword="true"/> when the bytes are a PNG signature and a valid header chunk.</returns>
    public static bool TryParse(ReadOnlySpan<byte> head, out PixelSize size)
    {
        size = default;
        if (head.Length < HeaderEnd || !head[..SignatureLength].SequenceEqual(_signature)
            || !head.Slice(ChunkTypeOffset, _headerType.Length).SequenceEqual(_headerType))
        {
            return false;
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(head.Slice(WidthOffset, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(head.Slice(HeightOffset, 4));
        if (width == 0 || height == 0 || width > int.MaxValue || height > int.MaxValue)
        {
            return false;
        }

        size = new PixelSize((int)width, (int)height);
        return true;
    }
}
