// <copyright file="FxClock.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Fixed-step clock: real frame time is accumulated and consumed in exact 1/60 s steps, so the simulation is
/// identical at any display refresh rate. Each step advances world time by the step scaled by
/// <see cref="TimeScale"/> (slow motion) and the hit-stop factor, which keeps the step count deterministic.
/// </summary>
public sealed class FxClock
{
    /// <summary>The fixed simulation step in seconds.</summary>
    public const double StepSeconds = 1.0 / 60.0;

    /// <summary>The fixed simulation step in seconds, as used by the per-particle math.</summary>
    public const float FixedDelta = 1f / 60f;

    /// <summary>The most steps one <see cref="Accumulate"/> call returns; any older backlog is dropped.</summary>
    public const int MaxStepsPerFrame = 8;

    /// <summary>The largest frame time accepted, so a stall (debugger, window drag) cannot cause a burst.</summary>
    public const double MaxFrameSeconds = 0.25;

    private const double StepEpsilon = 1e-9;

    private double _accumulator;
    private float _timeScale = 1f;

    /// <summary>Gets or sets the world-time multiplier for slow motion; 1 is real time and 0 freezes the world.</summary>
    public float TimeScale
    {
        get
        {
            return _timeScale;
        }

        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _timeScale = value;
        }
    }

    /// <summary>Gets the number of completed steps.</summary>
    public long StepCount { get; private set; }

    /// <summary>Gets the scaled world time in seconds.</summary>
    public double WorldTime { get; private set; }

    /// <summary>Gets the world time advanced by the last step.</summary>
    public float LastWorldDelta { get; private set; }

    /// <summary>Gets the fraction of a step accumulated but not yet simulated, in [0, 1).</summary>
    public float Alpha => (float)(_accumulator / StepSeconds);

    /// <summary>
    /// Adds real elapsed time and returns how many fixed steps are now due.
    /// </summary>
    /// <param name="realSeconds">The real time since the previous frame.</param>
    /// <returns>The number of steps to run, at most <see cref="MaxStepsPerFrame"/>.</returns>
    public int Accumulate(double realSeconds)
    {
        if (!double.IsFinite(realSeconds) || realSeconds <= 0)
        {
            return 0;
        }

        _accumulator += Math.Min(realSeconds, MaxFrameSeconds);
        int steps = (int)Math.Floor((_accumulator + StepEpsilon) / StepSeconds);
        if (steps > MaxStepsPerFrame)
        {
            _accumulator = 0;
            return MaxStepsPerFrame;
        }

        _accumulator = Math.Max(0, _accumulator - (steps * StepSeconds));
        return steps;
    }

    /// <summary>
    /// Records one completed step.
    /// </summary>
    /// <param name="scale">An extra multiplier for this step, such as the hit-stop factor.</param>
    /// <returns>The world time advanced by this step.</returns>
    public float CompleteStep(float scale)
    {
        float delta = FixedDelta * _timeScale * scale;
        StepCount++;
        WorldTime += delta;
        LastWorldDelta = delta;
        return delta;
    }

    /// <summary>
    /// Returns the clock to time zero.
    /// </summary>
    public void Reset()
    {
        _accumulator = 0;
        StepCount = 0;
        WorldTime = 0;
        LastWorldDelta = 0;
    }
}
