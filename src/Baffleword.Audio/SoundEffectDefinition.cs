// <copyright file="SoundEffectDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// One row of the sound-effect table.
/// </summary>
/// <param name="Files">The file names; with more than one, each play picks a random alternate that differs from the last.</param>
/// <param name="GainDb">Gain trim in dB (assets are already loudness-matched to their tier).</param>
/// <param name="Priority">The steal priority at the global voice cap.</param>
/// <param name="MaxVoices">The per-effect voice cap; a play beyond it steals this effect's oldest voice. 0 means unlimited.</param>
/// <param name="CooldownMs">Minimum milliseconds between plays; plays inside the window are ignored.</param>
/// <param name="PitchVarianceSemitones">Random pitch variation, plus or minus this many semitones, applied by resampling.</param>
/// <param name="DucksMusic">Whether the music bed ducks while the effect plays (stingers).</param>
internal sealed record SoundEffectDefinition(
    IReadOnlyList<string> Files,
    float GainDb = 0f,
    SoundPriority Priority = SoundPriority.Normal,
    int MaxVoices = 1,
    int CooldownMs = 0,
    float PitchVarianceSemitones = 0f,
    bool DucksMusic = false);
