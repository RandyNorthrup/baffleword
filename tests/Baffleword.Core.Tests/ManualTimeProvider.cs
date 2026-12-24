// <copyright file="ManualTimeProvider.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests;

/// <summary>
/// A deterministic <see cref="TimeProvider"/> whose clocks only move when <see cref="Advance"/> is called. The wall
/// clock can also be set anywhere (<see cref="SetUtcNow"/>), as a player changing the system clock would, without
/// moving the monotonic timestamp; and the local time zone is fixed per instance (UTC by default).
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo _zone;
    private long _timestamp;
    private DateTimeOffset _utcNow;

    public ManualTimeProvider()
        : this(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero))
    {
    }

    public ManualTimeProvider(DateTimeOffset start, TimeZoneInfo? zone = null)
    {
        _utcNow = start;
        _zone = zone ?? TimeZoneInfo.Utc;
    }

    public override TimeZoneInfo LocalTimeZone => _zone;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _timestamp;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(delta, TimeSpan.Zero);
        _timestamp += delta.Ticks;
        _utcNow += delta;
    }

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
}
