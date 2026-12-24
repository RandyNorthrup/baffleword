// <copyright file="ArcadeTileMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// One tile's motion in an Arcade board change: what kind, when it starts and how long it lasts, and how far from its
/// resting place it starts. <see cref="At"/> gives where the tile is drawn at any time since the change; the motion
/// always ends with the tile at rest (or, for a burst tile, gone).
/// </summary>
/// <param name="TileId">The tile.</param>
/// <param name="Kind">The kind of motion.</param>
/// <param name="Delay">When it starts, in seconds after the change.</param>
/// <param name="Duration">How long it lasts, in seconds.</param>
/// <param name="FromOffsetY">How far above its resting place it starts, in pixels (negative is up).</param>
/// <param name="Amplitude">A Shake's wobble, or a Drop's bounce, in pixels.</param>
public readonly record struct ArcadeTileMotion(int TileId, ArcadeTileMotionKind Kind, double Delay, double Duration, double FromOffsetY, double Amplitude)
{
    /// <summary>The share of a pop spent swelling before it shrinks away.</summary>
    public const double SwellShare = 0.35;

    /// <summary>How much a popping tile swells.</summary>
    public const double SwellScale = 1.16;

    /// <summary>When a revealed wildcard's letter starts to fade in: the reveal's frame 7 (6 frames at 16 fps).</summary>
    public const double RevealLetterStart = 0.375;

    /// <summary>When the letter is fully in: the end of the reveal's frame 8.</summary>
    public const double RevealLetterEnd = 0.5;

    /// <summary>Gets when the motion ends, in seconds after the change.</summary>
    public double End => Delay + Duration;

    /// <summary>
    /// Gets where the tile is drawn at a time since the change.
    /// </summary>
    /// <param name="seconds">The time since the change.</param>
    /// <returns>The tile's offsets, scale and opacities.</returns>
    public ArcadeTilePose At(double seconds)
    {
        double p = Duration <= 0 ? 1 : Math.Clamp((seconds - Delay) / Duration, 0, 1);
        return Kind switch
        {
            ArcadeTileMotionKind.Pop => PopAt(p, 1),
            ArcadeTileMotionKind.RevealPop => RevealPopAt(seconds),
            ArcadeTileMotionKind.Fall => ArcadeTilePose.Rest with { OffsetY = FromOffsetY * (1 - (p * p)) },
            ArcadeTileMotionKind.Drop => ArcadeTilePose.Rest with { OffsetY = DropOffset(p) },
            ArcadeTileMotionKind.Shake => ArcadeTilePose.Rest with { OffsetX = Amplitude * Math.Sin(p * Math.PI * 6) * (1 - p) },
            ArcadeTileMotionKind.FadeOut => ArcadeTilePose.Rest with { Opacity = 1 - p },
            ArcadeTileMotionKind.FadeIn => ArcadeTilePose.Rest with { Opacity = p },
            ArcadeTileMotionKind.Slide => ArcadeTilePose.Rest with { OffsetX = Amplitude * SlideLeft(p), OffsetY = FromOffsetY * SlideLeft(p) },
            ArcadeTileMotionKind.Flip => ArcadeTilePose.Rest with { Scale = 1 - (0.08 * Math.Sin(p * Math.PI)), LetterOpacity = Math.Abs(Math.Cos(p * Math.PI)) },
            _ => ArcadeTilePose.Rest,
        };
    }

    // How much of a slide's offset is left at a share of it: an ease-out, quick away and gentle in.
    private static double SlideLeft(double p) => Math.Pow(1 - p, 3);

    private static ArcadeTilePose PopAt(double p, double letterOpacity)
    {
        if (p < SwellShare)
        {
            double swell = p / SwellShare;
            return ArcadeTilePose.Rest with { Scale = 1 + ((SwellScale - 1) * Math.Sin(swell * Math.PI / 2)), LetterOpacity = letterOpacity };
        }

        double shrink = (p - SwellShare) / (1 - SwellShare);
        return ArcadeTilePose.Rest with
        {
            Scale = SwellScale * (1 - (0.8 * shrink * shrink)),
            Opacity = 1 - (shrink * shrink),
            LetterOpacity = letterOpacity,
        };
    }

    private ArcadeTilePose RevealPopAt(double seconds)
    {
        double t = seconds - Delay;
        double letter = Math.Clamp((t - RevealLetterStart) / (RevealLetterEnd - RevealLetterStart), 0, 1);
        if (t < RevealLetterEnd)
        {
            return ArcadeTilePose.Rest with { LetterOpacity = letter };
        }

        double popDuration = Math.Max(0.001, Duration - RevealLetterEnd);
        return PopAt(Math.Clamp((t - RevealLetterEnd) / popDuration, 0, 1), 1);
    }

    // Falls (accelerating) for the first 82% of the time, then one small bounce off the resting place.
    private double DropOffset(double p)
    {
        const double Land = 0.82;
        if (p >= 1)
        {
            return 0;
        }

        if (p < Land)
        {
            double fall = p / Land;
            return FromOffsetY * (1 - (fall * fall));
        }

        double bounce = (p - Land) / (1 - Land);
        return -Amplitude * Math.Sin(bounce * Math.PI);
    }
}
