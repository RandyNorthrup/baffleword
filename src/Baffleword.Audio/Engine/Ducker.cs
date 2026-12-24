// <copyright file="Ducker.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Gain envelope that lowers the music bed while a stinger plays.
/// </summary>
/// <remarks>
/// The duck depth moves linearly in decibels: it reaches <see cref="DepthDb"/> over the
/// attack time and returns to 0 dB over the release time, one step per sample.
/// </remarks>
internal sealed class Ducker
{
    private float _attackStep;
    private float _releaseStep;
    private float _amount;

    /// <summary>
    /// Initializes a new instance of the <see cref="Ducker"/> class.
    /// </summary>
    /// <param name="depthDb">The ducked level in dB (negative).</param>
    /// <param name="attackFrames">Frames to reach the ducked level.</param>
    /// <param name="releaseFrames">Frames to recover.</param>
    public Ducker(float depthDb, int attackFrames, int releaseFrames)
    {
        Configure(depthDb, attackFrames, releaseFrames);
    }

    /// <summary>Gets the ducked level in dB.</summary>
    public float DepthDb { get; private set; }

    /// <summary>Gets the current gain applied to the music bed.</summary>
    public float Gain { get; private set; } = 1f;

    /// <summary>
    /// Changes the depth and timing.
    /// </summary>
    /// <param name="depthDb">The ducked level in dB (zero or negative).</param>
    /// <param name="attackFrames">Frames to reach the ducked level.</param>
    /// <param name="releaseFrames">Frames to recover.</param>
    public void Configure(float depthDb, int attackFrames, int releaseFrames)
    {
        DepthDb = Math.Min(0f, depthDb);
        _attackStep = 1f / Math.Max(1, attackFrames);
        _releaseStep = 1f / Math.Max(1, releaseFrames);
        Gain = Decibels.ToGain(DepthDb * _amount);
    }

    /// <summary>
    /// Advances one frame.
    /// </summary>
    /// <param name="engaged">Whether a stinger is playing.</param>
    /// <returns>The music bed gain for this frame.</returns>
    public float Next(bool engaged)
    {
        if (engaged && _amount < 1f)
        {
            _amount = Math.Min(1f, _amount + _attackStep);
            Gain = Decibels.ToGain(DepthDb * _amount);
        }
        else if (!engaged && _amount > 0f)
        {
            _amount = Math.Max(0f, _amount - _releaseStep);
            Gain = Decibels.ToGain(DepthDb * _amount);
        }

        return Gain;
    }
}
