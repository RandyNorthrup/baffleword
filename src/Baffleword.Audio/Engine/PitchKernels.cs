// <copyright file="PitchKernels.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

using System.Collections.Concurrent;

/// <summary>
/// Shared real-time interpolation kernels for pitch shifting by resampling.
/// </summary>
/// <remarks>
/// Kernels are built on the calling (control) thread and cached by cutoff, so the audio
/// thread never allocates. Raising pitch lowers the cutoff so the resampled voice does not alias.
/// </remarks>
internal static class PitchKernels
{
    /// <summary>Taps on each side of the read position (16 taps in total).</summary>
    public const int HalfTaps = 8;

    /// <summary>Total taps per output frame; voices preallocate weight buffers of this size.</summary>
    public const int Taps = HalfTaps * 2;

    private const int Phases = 256;
    private const double Beta = 7.5;
    private const double Passband = 0.94;
    private const double CutoffResolution = 200.0;

    private static readonly ConcurrentDictionary<int, WindowedSincTable> _cache = new();

    /// <summary>
    /// Gets the kernel for a resampling ratio.
    /// </summary>
    /// <param name="ratio">Source frames advanced per output frame (above 1 raises pitch).</param>
    /// <returns>A cached kernel.</returns>
    public static WindowedSincTable ForRatio(double ratio)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ratio);
        double cutoff = Passband * Math.Min(1.0, 1.0 / ratio);
        int key = (int)Math.Round(cutoff * CutoffResolution);
        return _cache.GetOrAdd(key, static k => new WindowedSincTable(HalfTaps, Phases, k / CutoffResolution, Beta));
    }
}
