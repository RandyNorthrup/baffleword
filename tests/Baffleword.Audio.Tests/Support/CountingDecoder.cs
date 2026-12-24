// <copyright file="CountingDecoder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

using System.Collections.Concurrent;
using Baffleword.Audio.Decoding;

/// <summary>
/// Wraps the real decoder and counts every decode, per file.
/// </summary>
internal sealed class CountingDecoder : IAudioDecoder
{
    private readonly AudioFileDecoder _inner = new();
    private readonly ConcurrentDictionary<string, int> _perFile = new(StringComparer.Ordinal);
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public IReadOnlyDictionary<string, int> PerFile => _perFile;

    public DecodedAudio Decode(Stream stream, string name)
    {
        Interlocked.Increment(ref _count);
        _perFile.AddOrUpdate(Path.GetFileName(name), 1, static (_, n) => n + 1);
        return _inner.Decode(stream, name);
    }
}
