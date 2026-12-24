// <copyright file="SoundPlayOptions.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Per-trigger adjustments applied on top of a sound effect's table entry.
/// </summary>
/// <param name="PitchSemitones">
/// Pitch offset in semitones, applied by resampling (so duration changes with pitch).
/// Added to the effect's random pitch variation.
/// </param>
/// <param name="VolumeDb">Gain offset in decibels, added to the effect's table gain.</param>
public readonly record struct SoundPlayOptions(float PitchSemitones = 0f, float VolumeDb = 0f)
{
    /// <summary>
    /// Gets options that leave the table entry unchanged.
    /// </summary>
    public static SoundPlayOptions None => default;
}
