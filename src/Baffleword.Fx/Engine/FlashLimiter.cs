// <copyright file="FlashLimiter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The engine's flash scheduler (WCAG 2.3.1, three flashes or below): an effect that flashes asks before it does, and
/// at most <see cref="MaximumPerSecond"/> are granted in any one second; with flashes off (reduced motion) none are.
/// An effect refused its flash plays without it: a preset's flash layers stay dark, and a sheet with a calm segment
/// plays that instead of its flash frames.
/// </summary>
public sealed class FlashLimiter
{
    /// <summary>The most flashes granted in any one second.</summary>
    public const int MaximumPerSecond = 3;

    /// <summary>The name of a sheet's segment that leaves its flash out, played when the flash is refused.</summary>
    public const string CalmSegment = "calm";

    private const double WindowSeconds = 1.0;

    private readonly double[] _granted = new double[MaximumPerSecond];
    private int _count;
    private int _next;

    /// <summary>Gets or sets a value indicating whether flashes may be granted at all (off under reduced motion).</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets the number of flashes granted so far, for diagnostics and tests.</summary>
    public long Granted { get; private set; }

    /// <summary>Gets the number of flashes refused so far, for diagnostics and tests.</summary>
    public long Refused { get; private set; }

    /// <summary>
    /// Asks to flash now.
    /// </summary>
    /// <param name="now">The time now, in seconds.</param>
    /// <returns><see langword="true"/> when the flash may play; it then counts toward the second that follows.</returns>
    public bool TryFlash(double now)
    {
        // The oldest of the last three grants must be a whole second old, or a fourth would fall inside its second.
        if (!IsEnabled || (_count == MaximumPerSecond && now - _granted[_next] < WindowSeconds))
        {
            Refused++;
            return false;
        }

        _granted[_next] = now;
        _next = (_next + 1) % MaximumPerSecond;
        _count = Math.Min(_count + 1, MaximumPerSecond);
        Granted++;
        return true;
    }

    /// <summary>Forgets the flashes granted, as when the effects are cleared.</summary>
    public void Reset()
    {
        _count = 0;
        _next = 0;
    }
}
