// <copyright file="MusicTrackDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// One row of the music table.
/// </summary>
/// <param name="File">The file name in the music directory.</param>
/// <param name="LoopStartFrame">First frame of the loop region, at 48 kHz.</param>
/// <param name="LoopEndFrame">Frame after the loop region, at 48 kHz: playback wraps from here to <paramref name="LoopStartFrame"/>.</param>
/// <param name="IsStinger">Whether the track plays once instead of looping.</param>
/// <param name="GainDb">Gain trim in dB (tracks are already mastered to -20 LUFS, stingers to -18 LUFS).</param>
/// <param name="SyncGroup">Matching loops that share a musical timeline.</param>
internal sealed record MusicTrackDefinition(
    string File,
    long LoopStartFrame,
    long LoopEndFrame,
    bool IsStinger = false,
    float GainDb = 0f,
    string? SyncGroup = null);
