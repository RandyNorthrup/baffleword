// <copyright file="ScreenShake.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Trauma-based screen shake: the offset is <c>max · trauma² · smooth noise</c> and trauma decays linearly, so
/// small hits barely move and big hits ring down smoothly. Disabled shake ignores trauma and samples zero.
/// </summary>
public sealed class ScreenShake
{
    private const int NoiseChannelX = 11;
    private const int NoiseChannelY = 23;
    private const int NoiseChannelTilt = 37;

    private float _trauma;
    private bool _isEnabled = true;

    /// <summary>Gets or sets the largest offset at full trauma, in device-independent pixels.</summary>
    public float MaxOffset { get; set; } = 14f;

    /// <summary>Gets or sets the largest tilt at full trauma, in degrees.</summary>
    public float MaxRotationDegrees { get; set; } = 1.2f;

    /// <summary>Gets or sets the noise frequency in hertz.</summary>
    public float Frequency { get; set; } = 22f;

    /// <summary>Gets or sets the trauma lost per second.</summary>
    public float DecayPerSecond { get; set; } = 1.6f;

    /// <summary>Gets the current trauma in [0, 1].</summary>
    public float Trauma => _trauma;

    /// <summary>Gets or sets a value indicating whether the shake may move anything; disabling clears trauma.</summary>
    public bool IsEnabled
    {
        get
        {
            return _isEnabled;
        }

        set
        {
            _isEnabled = value;
            if (!value)
            {
                _trauma = 0f;
            }
        }
    }

    /// <summary>
    /// Adds trauma, capped at 1. Ignored while disabled.
    /// </summary>
    /// <param name="amount">The trauma to add.</param>
    public void AddTrauma(float amount)
    {
        if (_isEnabled && amount > 0f)
        {
            _trauma = Math.Min(1f, _trauma + amount);
        }
    }

    /// <summary>
    /// Decays trauma by real (unscaled) time, so hit-stop does not prolong the shake.
    /// </summary>
    /// <param name="realDelta">The real time step.</param>
    public void Update(float realDelta) => _trauma = Math.Max(0f, _trauma - (DecayPerSecond * realDelta));

    /// <summary>
    /// Samples the shake at a time.
    /// </summary>
    /// <param name="time">The time in seconds; the same time and trauma always give the same sample.</param>
    /// <returns>The offset and tilt, or zero while disabled or calm.</returns>
    public ShakeSample Sample(double time)
    {
        if (!_isEnabled || _trauma <= 0f)
        {
            return default;
        }

        float strength = _trauma * _trauma;
        float x = (float)(time * Frequency);
        return new ShakeSample(
            MaxOffset * strength * FxNoise.Gradient1(x, NoiseChannelX),
            MaxOffset * strength * FxNoise.Gradient1(x, NoiseChannelY),
            MaxRotationDegrees * strength * FxNoise.Gradient1(x, NoiseChannelTilt));
    }

    /// <summary>
    /// Stops the shake immediately.
    /// </summary>
    public void Reset() => _trauma = 0f;
}
