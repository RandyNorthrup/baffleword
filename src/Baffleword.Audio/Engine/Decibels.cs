// <copyright file="Decibels.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Decibel and linear gain conversions.
/// </summary>
internal static class Decibels
{
    /// <summary>
    /// Converts decibels to a linear amplitude gain.
    /// </summary>
    /// <param name="decibels">The level in dB.</param>
    /// <returns>The linear gain.</returns>
    public static float ToGain(float decibels) => MathF.Pow(10f, decibels / 20f);

    /// <summary>
    /// Converts a semitone offset to a playback-rate ratio (source frames per output frame).
    /// </summary>
    /// <param name="semitones">The pitch offset in semitones.</param>
    /// <returns>The resampling ratio; 1 means unchanged pitch.</returns>
    public static double SemitonesToRatio(double semitones) => Math.Pow(2.0, semitones / 12.0);
}
