// <copyright file="MusicRequest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Everything the audio thread needs to start a music track.
/// </summary>
/// <param name="Clip">The decoded track.</param>
/// <param name="LoopStartFrame">First frame of the loop region.</param>
/// <param name="LoopEndFrame">Frame after the last frame of the loop region (playback wraps here).</param>
/// <param name="Loop">Whether the loop region repeats; otherwise the track plays once.</param>
/// <param name="Gain">The linear track gain.</param>
/// <param name="FadeFrames">The fade-in (and crossfade) length in frames.</param>
/// <param name="SyncGroup">Optional group of time-aligned loops.</param>
internal readonly record struct MusicRequest(
    PcmClip Clip,
    long LoopStartFrame,
    long LoopEndFrame,
    bool Loop,
    float Gain,
    int FadeFrames,
    string? SyncGroup = null);
