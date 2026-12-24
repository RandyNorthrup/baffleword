// <copyright file="MixFormat.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// The engine's single internal format: 48 kHz, stereo, interleaved float.
/// Every clip is converted to it once, at load, so the mixer never converts.
/// </summary>
internal static class MixFormat
{
    /// <summary>The mix and device sample rate in hertz.</summary>
    public const int SampleRate = 48000;

    /// <summary>The mix and device channel count (interleaved left, right).</summary>
    public const int Channels = 2;

    /// <summary>
    /// Converts a duration to a whole number of frames at <see cref="SampleRate"/>.
    /// </summary>
    /// <param name="duration">The duration; negative values count as zero.</param>
    /// <returns>The frame count.</returns>
    public static int ToFrames(TimeSpan duration)
    {
        double frames = Math.Round(duration.TotalSeconds * SampleRate);
        return frames <= 0 ? 0 : (int)Math.Min(frames, int.MaxValue);
    }
}
