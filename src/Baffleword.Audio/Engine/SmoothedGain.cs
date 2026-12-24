// <copyright file="SmoothedGain.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// A gain that ramps linearly, per sample, toward its target so level changes never click.
/// </summary>
internal sealed class SmoothedGain
{
    private readonly float _step;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmoothedGain"/> class.
    /// </summary>
    /// <param name="initial">The starting (and target) gain.</param>
    /// <param name="rampFrames">Frames needed to move by a gain of 1.0.</param>
    public SmoothedGain(float initial, int rampFrames)
    {
        Current = initial;
        Target = initial;
        _step = 1f / Math.Max(1, rampFrames);
    }

    /// <summary>Gets the current gain.</summary>
    public float Current { get; private set; }

    /// <summary>Gets or sets the gain to ramp toward.</summary>
    public float Target { get; set; }

    /// <summary>Gets a value indicating whether the gain has reached zero and is staying there.</summary>
    public bool IsSilent => Current <= 0f && Target <= 0f;

    /// <summary>
    /// Advances one frame.
    /// </summary>
    /// <returns>The gain for this frame.</returns>
    public float Next()
    {
        if (Current < Target)
        {
            Current = Math.Min(Target, Current + _step);
        }
        else if (Current > Target)
        {
            Current = Math.Max(Target, Current - _step);
        }

        return Current;
    }
}
