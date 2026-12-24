// <copyright file="VoiceRequest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Everything the audio thread needs to start one sound-effect voice, prepared on the control thread.
/// </summary>
/// <param name="Clip">The decoded clip.</param>
/// <param name="EffectId">The effect key, for per-effect voice caps.</param>
/// <param name="Gain">The linear voice gain.</param>
/// <param name="Ratio">Source frames per output frame; 1 plays at the original pitch.</param>
/// <param name="Kernel">The interpolation kernel when <paramref name="Ratio"/> is not 1.</param>
/// <param name="Priority">The steal priority.</param>
/// <param name="MaxVoices">The per-effect voice cap; 0 means unlimited.</param>
/// <param name="DucksMusic">Whether the music bed ducks while the voice plays.</param>
/// <param name="Loop">Whether the voice loops until stopped.</param>
/// <param name="Handle">The handle that controls the voice, if any.</param>
internal readonly record struct VoiceRequest(
    PcmClip Clip,
    int EffectId,
    float Gain,
    double Ratio,
    WindowedSincTable? Kernel,
    SoundPriority Priority,
    int MaxVoices,
    bool DucksMusic,
    bool Loop,
    SoundHandle? Handle);
