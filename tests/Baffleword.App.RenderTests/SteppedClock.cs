// <copyright file="SteppedClock.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

/// <summary>
/// A clock that moves only when a test steps it. Given to a window's effect layers and board motion (see
/// <see cref="Baffleword.Fx.Avalonia.FxLayer.TimeProviderProperty"/>), it makes them reach the same moments at any
/// machine speed: no real time passes between two frames, only the step.
/// </summary>
internal sealed class SteppedClock : TimeProvider
{
    private long _ticks;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    /// <summary>
    /// Moves the clock forward.
    /// </summary>
    /// <param name="time">How far.</param>
    public void Advance(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);
        Interlocked.Add(ref _ticks, time.Ticks);
    }
}
