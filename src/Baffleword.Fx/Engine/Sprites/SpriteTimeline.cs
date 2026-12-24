// <copyright file="SpriteTimeline.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// When each frame of a sprite clip shows: the frame to draw at any play time, whether the clip has finished, and the
/// markers (impact, release) crossed between two times. Frames last their manifest's <c>frame_durations_ms</c>, or
/// 1/fps each, divided by the clip's <see cref="SpriteClip.Rate"/> when it plays faster. Pure, and allocation-free after
/// it is built; drawing is <see cref="SpriteSheet"/>'s job, and any clock can drive it, so tests step it exactly.
/// </summary>
/// <remarks>
/// <para>
/// A clip plays one of the ways <see cref="SpriteClipMode"/> names: once (holding its last frame), a loop, a named
/// segment or a range of frames once, an intro (the frames before a named segment) running into that segment looping,
/// or every frame once followed by the idle frame held for <c>idle_hold_ms</c>, over and over.
/// </para>
/// <para>
/// An impact comes as its frame starts, the moment the hit shows. A release comes as its frame ends (as the next frame
/// starts, or as the clip ends): the release frame is the last that draws what the sheet lets go, so whatever takes it
/// over (a flying coin) never shows beside it.
/// </para>
/// <para>
/// Under reduced motion a repeating clip shows one still frame (the idle frame; else, for an intro, its loop's first
/// frame; else the first), and a one-shot crossfades from its first frame to its last over
/// <see cref="ReducedMotionCrossfade"/>, so the outcome still reads without the motion. Its markers all fire as the
/// crossfade ends. A still sheet (static, or an atlas with no rate) always shows its clip's first frame and never
/// finishes.
/// </para>
/// </remarks>
public sealed class SpriteTimeline
{
    /// <summary>How long a one-shot's crossfade from its first frame to its last lasts under reduced motion.</summary>
    public static readonly TimeSpan ReducedMotionCrossfade = TimeSpan.FromMilliseconds(180);

    // A frame boundary computed from a rate lands a fraction of a tick off; times this close to it count as reached.
    private const long ToleranceTicks = 10;

    private readonly int[] _frames;
    private readonly long[] _starts;
    private readonly long _length;
    private readonly long _loopStart;
    private readonly long _impact;
    private readonly long _release;

    private SpriteTimeline(SpriteClip clip, bool reducedMotion, bool still, int[] frames, long[] starts, long length, long loopStart, int stillFrame, long impact, long release)
    {
        Clip = clip;
        IsReducedMotion = reducedMotion;
        IsStill = still;
        _frames = frames;
        _starts = starts;
        _length = length;
        _loopStart = loopStart;
        StillFrame = stillFrame;
        _impact = impact;
        _release = release;
    }

    /// <summary>Gets the clip.</summary>
    public SpriteClip Clip { get; }

    /// <summary>Gets a value indicating whether the clip plays under reduced motion.</summary>
    public bool IsReducedMotion { get; }

    /// <summary>Gets a value indicating whether the sheet never plays (static, or an atlas with no rate).</summary>
    public bool IsStill { get; }

    /// <summary>Gets a value indicating whether the clip repeats, so it never finishes.</summary>
    public bool IsLooping => Clip.IsLooping;

    /// <summary>Gets the frame a repeating clip shows under reduced motion.</summary>
    public int StillFrame { get; }

    /// <summary>Gets the clip's first frame.</summary>
    public int FirstFrame => _frames[0];

    /// <summary>Gets the clip's last frame: the one a one-shot holds.</summary>
    public int LastFrame => _frames[^1];

    /// <summary>
    /// Gets how long one pass of the clip lasts: a one-shot's whole length, a loop's cycle (with an intro, the intro and
    /// one cycle; with an idle hold, the frames and the hold). Under reduced motion a one-shot lasts
    /// <see cref="ReducedMotionCrossfade"/>; a still sheet lasts no time.
    /// </summary>
    public TimeSpan Duration => IsReducedMotion && !IsLooping && !IsStill ? ReducedMotionCrossfade : TimeSpan.FromTicks(_length);

    /// <summary>
    /// Builds the timeline of a clip of a sheet.
    /// </summary>
    /// <param name="manifest">The sheet's manifest.</param>
    /// <param name="clip">The clip.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>The timeline.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A range reaches past the sheet's frames.</exception>
    /// <exception cref="KeyNotFoundException">The clip names a segment the manifest lacks.</exception>
    public static SpriteTimeline For(SpriteSheetManifest manifest, SpriteClip clip, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        List<(int Frame, double Ms)> steps = [];
        int loopStep = 0;
        double rate = clip.Rate > 0 ? clip.Rate : 1;
        void Add(int first, int last, bool reversed)
        {
            for (int i = 0; i <= last - first; i++)
            {
                int frame = reversed ? last - i : first + i;
                steps.Add((frame, manifest.FrameDuration(frame).TotalMilliseconds / rate));
            }
        }

        int count = manifest.FrameCount;
        switch (clip.Mode)
        {
            case SpriteClipMode.Segment:
                (int first, int last) = manifest.SegmentFrames(clip.Segment!);
                Add(first, last, clip.IsReversed);
                break;
            case SpriteClipMode.Range:
                if (clip.Last >= count)
                {
                    throw new ArgumentOutOfRangeException(nameof(clip), clip.Last, $"The sheet has {count} frames.");
                }

                Add(clip.First, clip.Last, clip.IsReversed);
                break;
            case SpriteClipMode.IntroThenLoop:
                (int loopFirst, int loopLast) = manifest.SegmentFrames(clip.Segment!);
                Add(0, loopFirst - 1, reversed: false);
                loopStep = steps.Count;
                Add(loopFirst, loopLast, reversed: false);
                break;
            case SpriteClipMode.IdleCycle:
                Add(0, count - 1, reversed: false);
                if (manifest.IdleHoldMs > 0f)
                {
                    steps.Add((manifest.IdleFrame > 0 ? manifest.IdleFrame - 1 : count - 1, manifest.IdleHoldMs / rate));
                }

                break;
            default:
                Add(0, count - 1, clip.IsReversed && clip.Mode == SpriteClipMode.Once);
                break;
        }

        int[] frames = [.. steps.Select(step => step.Frame)];
        long[] starts = new long[frames.Length];
        double at = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            starts[i] = (long)Math.Floor(at * TimeSpan.TicksPerMillisecond);
            at += steps[i].Ms;
        }

        long length = (long)Math.Floor(at * TimeSpan.TicksPerMillisecond);
        int stillFrame = manifest.IdleFrame > 0 ? manifest.IdleFrame - 1 : frames[Math.Min(loopStep, frames.Length - 1)];

        // The manifests number marker frames from 1; 0 is none.
        int StepOf(int frame) => frame > 0 ? Array.IndexOf(frames, frame - 1) : -1;
        long FrameStart(int frame)
        {
            int step = StepOf(frame);
            return step < 0 ? -1 : starts[step];
        }

        long FrameEnd(int frame)
        {
            int step = StepOf(frame);
            if (step < 0)
            {
                return -1;
            }

            return step + 1 < starts.Length ? starts[step + 1] : length;
        }

        return new SpriteTimeline(
            clip,
            reducedMotion,
            manifest.IsStill,
            frames,
            starts,
            length,
            loopStep < frames.Length ? starts[loopStep] : length,
            stillFrame,
            FrameStart(manifest.ImpactFrame),
            FrameEnd(manifest.ReleaseFrame));
    }

    /// <summary>
    /// Gets the frame to draw.
    /// </summary>
    /// <param name="elapsed">The play time since the clip started; negative counts as zero.</param>
    /// <returns>The frame, and during a reduced-motion crossfade the frame fading in.</returns>
    public SpriteFrame At(TimeSpan elapsed)
    {
        if (IsStill || _length <= 0)
        {
            return SpriteFrame.Of(FirstFrame);
        }

        if (IsReducedMotion)
        {
            if (IsLooping)
            {
                return SpriteFrame.Of(StillFrame);
            }

            float blend = Math.Clamp((float)(Math.Max(0L, elapsed.Ticks) / (double)ReducedMotionCrossfade.Ticks), 0f, 1f);
            return blend >= 1f ? SpriteFrame.Of(LastFrame) : new SpriteFrame(FirstFrame, LastFrame, blend);
        }

        long t = Math.Max(0L, elapsed.Ticks) + ToleranceTicks;
        if (t >= _length)
        {
            if (!IsLooping)
            {
                return SpriteFrame.Of(LastFrame);
            }

            long cycle = _length - _loopStart;
            t = cycle > 0 ? _loopStart + ((t - _loopStart) % cycle) : _loopStart;
        }

        int index = Array.BinarySearch(_starts, t);
        return SpriteFrame.Of(_frames[index >= 0 ? index : ~index - 1]);
    }

    /// <summary>
    /// Gets a value indicating whether a one-shot has played through; a repeating clip or a still sheet never finishes.
    /// </summary>
    /// <param name="elapsed">The play time since the clip started.</param>
    /// <returns><see langword="true"/> once every frame has shown for its full time (or the crossfade has ended).</returns>
    public bool IsFinished(TimeSpan elapsed)
    {
        if (IsLooping || IsStill)
        {
            return false;
        }

        return IsReducedMotion ? elapsed >= ReducedMotionCrossfade : elapsed.Ticks + ToleranceTicks >= _length;
    }

    /// <summary>
    /// Gets when a marker comes, in the clip's first pass: an impact as its frame starts, a release as its frame ends.
    /// </summary>
    /// <param name="marker">One marker.</param>
    /// <returns>The time; under reduced motion a one-shot's markers all come as its crossfade ends; <see langword="null"/>
    /// when the clip never shows the marker's frame.</returns>
    public TimeSpan? MarkerTime(SpriteMarkers marker)
    {
        long at = marker switch
        {
            SpriteMarkers.Impact => _impact,
            SpriteMarkers.Release => _release,
            _ => -1,
        };

        if (at < 0 || IsStill || (IsReducedMotion && IsLooping))
        {
            return null;
        }

        return IsReducedMotion ? ReducedMotionCrossfade : TimeSpan.FromTicks(at);
    }

    /// <summary>
    /// Gets the markers that come (see <see cref="MarkerTime"/>) after one time and no later than another, in the clip's
    /// first pass; each marker is crossed once. A time within the frame-boundary tolerance of a marker counts as reaching it, for both
    /// times alike, so a marker reached by one check is never crossed again by the next.
    /// </summary>
    /// <param name="previous">The previous time checked, or <see langword="null"/> at the clip's start.</param>
    /// <param name="now">The time now.</param>
    /// <returns>The markers crossed.</returns>
    public SpriteMarkers Crossed(TimeSpan? previous, TimeSpan now)
    {
        SpriteMarkers crossed = SpriteMarkers.None;
        ReadOnlySpan<SpriteMarkers> markers = [SpriteMarkers.Impact, SpriteMarkers.Release];
        foreach (SpriteMarkers marker in markers)
        {
            if (MarkerTime(marker) is { } at && (previous is not { } before || Reached(before) < at.Ticks) && Reached(now) >= at.Ticks)
            {
                crossed |= marker;
            }
        }

        return crossed;
    }

    /// <summary>
    /// Gets when the clip first shows a frame.
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>The play time it starts, in the clip's first pass; <see langword="null"/> when the clip never shows it.</returns>
    public TimeSpan? StartOf(int frame)
    {
        int step = Array.IndexOf(_frames, frame);
        return step < 0 ? null : TimeSpan.FromTicks(_starts[step]);
    }

    // A time as far as it reaches: within the tolerance of a frame boundary counts as on it.
    private static long Reached(TimeSpan time) => time.Ticks + ToleranceTicks;
}
