// <copyright file="TitleMotionPlanner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Baffleword.App.Looks;

/// <summary>
/// The title props' hint motions as functions of time: small, quick and damped, each a nod to its world (flowers sway, a
/// snow globe is shaken, an ember stone rumbles, a ship rocks, a watch ticks, a book or chart swells, a TV or idol
/// hops). Every motion starts and ends exactly at rest. Under reduced motion nothing moves: a soft glow behind the prop
/// fades in and out instead.
/// </summary>
public static class TitleMotionPlanner
{
    // The last stretch of every motion fades to rest, so it ends exactly still whatever its phase.
    private const double SettleSeconds = 0.15;

    // How long the reduced-motion glow lasts.
    private static readonly TimeSpan _glowDuration = TimeSpan.FromSeconds(0.8);

    /// <summary>
    /// Gets how long a hint lasts.
    /// </summary>
    /// <param name="motion">The prop's motion.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>The duration.</returns>
    public static TimeSpan Duration(TitleMotion motion, bool reducedMotion) => reducedMotion ? _glowDuration : TimeSpan.FromSeconds(motion switch
    {
        TitleMotion.Sway => 1.3,
        TitleMotion.Shake => 1.0,
        TitleMotion.Rumble => 1.0,
        TitleMotion.Rock => 1.8,
        TitleMotion.Tick => 1.0,
        TitleMotion.Pulse => 1.0,
        TitleMotion.Hop => 0.8,
        _ => throw new ArgumentOutOfRangeException(nameof(motion), motion, "Unknown motion."),
    });

    /// <summary>
    /// Gets where a prop is at a moment of its hint.
    /// </summary>
    /// <param name="motion">The prop's motion.</param>
    /// <param name="elapsed">The time since the hint began.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>The keyframe; <see cref="TitleKeyframe.Rest"/> before the start and from the end on.</returns>
    public static TitleKeyframe Sample(TitleMotion motion, TimeSpan elapsed, bool reducedMotion)
    {
        double duration = Duration(motion, reducedMotion).TotalSeconds;
        double t = elapsed.TotalSeconds;
        if (t <= 0 || t >= duration)
        {
            return TitleKeyframe.Rest;
        }

        if (reducedMotion)
        {
            return TitleKeyframe.Rest with { Glow = Math.Sin(Math.PI * t / duration) };
        }

        double settle = Settle(t, duration);
        return motion switch
        {
            TitleMotion.Sway => TitleKeyframe.Rest with { Angle = 6 * Math.Sin(2 * Math.PI * 1.5 * t) * Math.Exp(-t / 0.5) * settle },
            TitleMotion.Shake => Shake(t, settle),
            TitleMotion.Rumble => Rumble(t, duration),
            TitleMotion.Rock => TitleKeyframe.Rest with { Angle = 5 * Math.Sin(2 * Math.PI * 0.9 * t) * Math.Exp(-t / 0.9) * settle },
            TitleMotion.Tick => TitleKeyframe.Rest with { Angle = 3 * Math.Tanh(6 * Math.Sin(2 * Math.PI * 2.5 * t)) * Math.Min(1, t / 0.03) * settle },
            TitleMotion.Pulse => Swell(1 + (0.05 * Math.Pow(Math.Sin(2 * Math.PI * t / duration), 2))),
            TitleMotion.Hop => Hop(t),
            _ => throw new ArgumentOutOfRangeException(nameof(motion), motion, "Unknown motion."),
        };
    }

    // 1 for most of the motion, easing to 0 over its last stretch.
    private static double Settle(double t, double duration)
    {
        double left = (duration - t) / SettleSeconds;
        return left >= 1 ? 1 : left * left * (3 - (2 * left));
    }

    private static TitleKeyframe Shake(double t, double settle)
    {
        double envelope = Math.Exp(-t / 0.35) * settle;
        double phase = 2 * Math.PI * 5 * t;
        return TitleKeyframe.Rest with { OffsetX = 0.04 * Math.Sin(phase) * envelope, Angle = 1.5 * Math.Cos(phase) * envelope };
    }

    // Quick small jolts under a swell that rises and falls with the motion.
    private static TitleKeyframe Rumble(double t, double duration)
    {
        double envelope = Math.Sin(Math.PI * t / duration);
        double swell = 1 + (0.035 * envelope * envelope);
        return new TitleKeyframe(
            0,
            0.012 * Math.Sin(2 * Math.PI * 13 * t) * envelope,
            0.006 * Math.Sin(2 * Math.PI * 17 * t) * envelope,
            swell,
            swell,
            0);
    }

    private static TitleKeyframe Swell(double scale) => TitleKeyframe.Rest with { ScaleX = scale, ScaleY = scale };

    // Crouch, jump, land with a squash, settle.
    private static TitleKeyframe Hop(double t)
    {
        const double Crouch = 0.08;
        const double Air = 0.36;
        const double Land = 0.2;
        if (t < Crouch)
        {
            double crouch = Math.Sin(Math.PI * t / Crouch);
            return TitleKeyframe.Rest with { ScaleX = 1 + (0.04 * crouch), ScaleY = 1 - (0.06 * crouch) };
        }

        if (t < Crouch + Air)
        {
            double u = (t - Crouch) / Air;
            return TitleKeyframe.Rest with { OffsetY = -0.14 * 4 * u * (1 - u) };
        }

        if (t < Crouch + Air + Land)
        {
            double squash = Math.Sin(Math.PI * (t - Crouch - Air) / Land);
            return TitleKeyframe.Rest with { ScaleX = 1 + (0.06 * squash), ScaleY = 1 - (0.08 * squash) };
        }

        return TitleKeyframe.Rest;
    }
}
