// <copyright file="ArcadeTimer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// An arcade session's clock: the play time left, drained at <see cref="DrainRate"/> times real play time, with time
/// added by words and bonuses (never above <see cref="MaximumTime"/>) and two time effects for the consumables: slow
/// (the clock drains at <see cref="SlowedRate"/> of its speed) and freeze (it stops). Effects run on real play time,
/// and a slow waits out a freeze: its time runs only while the clock isn't frozen, so a freeze never spends it.
/// </summary>
public sealed class ArcadeTimer
{
    private double _drainRate = 1.0;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeTimer"/> class.
    /// </summary>
    /// <param name="start">The time on the clock at the start; above zero.</param>
    /// <param name="maximum">The most time the clock can hold; <see langword="null"/> for no limit.</param>
    /// <param name="slowedRate">
    /// How fast a slowed clock drains, above 0 and below 1; the shipped <see cref="ArcadeTuning.SlowedClockRate"/> (0.5,
    /// Slow-mo's 50%) when <see langword="null"/>.
    /// </param>
    public ArcadeTimer(TimeSpan start, TimeSpan? maximum = null, double? slowedRate = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(start, TimeSpan.Zero);
        if (maximum is { } limit && limit < start)
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), limit, "The clock's maximum can't be below its start.");
        }

        double rate = slowedRate ?? ArcadeTuning.Shipped.SlowedClockRate;
        if (!(rate > 0 && rate < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(slowedRate), rate, "A slowed clock drains above 0 and below 1 times its speed.");
        }

        Remaining = start;
        MaximumTime = maximum;
        SlowedRate = rate;
    }

    /// <summary>Gets how fast a slowed clock drains, as a share of its speed.</summary>
    public double SlowedRate { get; }

    /// <summary>Gets the play time left, never negative.</summary>
    public TimeSpan Remaining { get; private set; }

    /// <summary>Gets the most time the clock can hold, or <see langword="null"/> for no limit.</summary>
    public TimeSpan? MaximumTime { get; }

    /// <summary>
    /// Gets the real play time the clock has run: up to the moment it ran out, however long the last
    /// <see cref="Advance"/> was (an Endless run's survival time).
    /// </summary>
    public TimeSpan Elapsed { get; private set; }

    /// <summary>Gets a value indicating whether the time has run out.</summary>
    public bool IsOut => Remaining <= TimeSpan.Zero;

    /// <summary>Gets the slow effect's time left, held while the clock is frozen; zero when no slow is on.</summary>
    public TimeSpan SlowRemaining { get; private set; }

    /// <summary>Gets the freeze effect's time left; zero when the clock is not frozen.</summary>
    public TimeSpan FreezeRemaining { get; private set; }

    /// <summary>Gets a value indicating whether the clock is frozen.</summary>
    public bool IsFrozen => FreezeRemaining > TimeSpan.Zero;

    /// <summary>Gets a value indicating whether the clock is slowed (and not frozen; a slow waits out a freeze).</summary>
    public bool IsSlowed => SlowRemaining > TimeSpan.Zero && !IsFrozen;

    /// <summary>
    /// Gets or sets how fast the clock drains, as a multiple of real play time (Endless waves raise it); at least 0.
    /// </summary>
    public double DrainRate
    {
        get
        {
            return _drainRate;
        }

        set
        {
            if (value < 0 || !double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The drain rate must be zero or more.");
            }

            _drainRate = value;
        }
    }

    /// <summary>
    /// Adds time to the clock, or takes it away when negative; the clock stays from zero to its maximum.
    /// </summary>
    /// <param name="amount">The time to add.</param>
    /// <returns>The change actually made.</returns>
    public TimeSpan Add(TimeSpan amount)
    {
        TimeSpan before = Remaining;
        TimeSpan after = before + amount;
        if (after < TimeSpan.Zero)
        {
            after = TimeSpan.Zero;
        }

        if (MaximumTime is { } maximum && after > maximum)
        {
            after = maximum;
        }

        Remaining = after;
        return after - before;
    }

    /// <summary>
    /// Slows the clock for a while; a slow already running takes the longer of the two times.
    /// </summary>
    /// <param name="duration">How long, in real play time.</param>
    public void Slow(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        SlowRemaining = duration > SlowRemaining ? duration : SlowRemaining;
    }

    /// <summary>
    /// Stops the clock for a while; a freeze already running takes the longer of the two times.
    /// </summary>
    /// <param name="duration">How long, in real play time.</param>
    public void Freeze(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        FreezeRemaining = duration > FreezeRemaining ? duration : FreezeRemaining;
    }

    /// <summary>
    /// Lets real play time pass: the clock drains by the drain rate, less while slowed and not at all while frozen, and
    /// a slow's time runs only once a freeze is done. A clock that has run out stays out, and stops counting
    /// <see cref="Elapsed"/> at the moment it ran out.
    /// </summary>
    /// <param name="elapsed">The real play time since the previous call.</param>
    /// <returns>The clock time drained.</returns>
    public TimeSpan Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (IsOut)
        {
            return TimeSpan.Zero;
        }

        // Frozen first, with the slow waiting it out; then slowed for the slow's time; then normal.
        TimeSpan frozen = Min(elapsed, FreezeRemaining);
        TimeSpan running = elapsed - frozen;
        TimeSpan slowed = Min(running, SlowRemaining);
        TimeSpan normal = running - slowed;
        double drainedTicks = DrainRate * ((slowed.Ticks * SlowedRate) + normal.Ticks);
        TimeSpan drained = TimeSpan.FromTicks((long)Math.Round(drainedTicks, MidpointRounding.AwayFromZero));

        TimeSpan before = Remaining;
        if (drained >= Remaining)
        {
            Elapsed += Min(elapsed, TimeToDrain(Remaining, frozen, slowed));
            Remaining = TimeSpan.Zero;
        }
        else
        {
            Elapsed += elapsed;
            Remaining -= drained;
        }

        FreezeRemaining -= frozen;
        SlowRemaining -= slowed;
        return before - Remaining;
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    // The real play time a step took to drain what was left: through the freeze, then the slowed time, then normal
    // time, rounded up to the tick. Called only when the step drained it all, so the drain rate is above zero.
    private TimeSpan TimeToDrain(TimeSpan left, TimeSpan frozen, TimeSpan slowed)
    {
        double slowRate = DrainRate * SlowedRate;
        double slowDrain = slowRate * slowed.Ticks;
        double ticks = left.Ticks <= slowDrain
            ? frozen.Ticks + (left.Ticks / slowRate)
            : frozen.Ticks + slowed.Ticks + ((left.Ticks - slowDrain) / DrainRate);
        return TimeSpan.FromTicks((long)Math.Ceiling(ticks));
    }
}
