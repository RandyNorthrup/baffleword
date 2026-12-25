// <copyright file="SpriteClip.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// What part of a sprite sheet plays, and how (<see cref="SpriteClipMode"/>).
/// </summary>
public readonly record struct SpriteClip
{
    /// <summary>Gets every frame once, holding the last.</summary>
    public static SpriteClip Once { get; } = new() { Mode = SpriteClipMode.Once };

    /// <summary>Gets every frame, looping.</summary>
    public static SpriteClip Loop { get; } = new() { Mode = SpriteClipMode.Loop };

    /// <summary>Gets every frame once, then the idle frame held for the manifest's idle time, over and over.</summary>
    public static SpriteClip IdleCycle { get; } = new() { Mode = SpriteClipMode.IdleCycle };

    /// <summary>Gets how the clip plays.</summary>
    public SpriteClipMode Mode { get; init; }

    /// <summary>Gets the named segment, for <see cref="SpriteClipMode.Segment"/> and <see cref="SpriteClipMode.IntroThenLoop"/>.</summary>
    public string? Segment { get; init; }

    /// <summary>Gets the first frame (zero-based) of a <see cref="SpriteClipMode.Range"/>.</summary>
    public int First { get; init; }

    /// <summary>Gets the last frame (zero-based, inclusive) of a <see cref="SpriteClipMode.Range"/>.</summary>
    public int Last { get; init; }

    /// <summary>Gets a value indicating whether a one-shot plays from its last frame to its first.</summary>
    public bool IsReversed { get; init; }

    /// <summary>
    /// Gets how many times its sheet's own speed the clip plays (2 shows each frame for half its time); 0, the default,
    /// plays it at the sheet's own speed.
    /// </summary>
    public double Rate { get; init; }

    /// <summary>Gets a value indicating whether the clip repeats.</summary>
    public bool IsLooping => Mode is SpriteClipMode.Loop or SpriteClipMode.IntroThenLoop or SpriteClipMode.IdleCycle;

    /// <summary>
    /// Gets the clip a sheet plays by default: an idle cycle for a looping sheet that holds an idle frame between plays,
    /// a loop for another looping sheet, and every frame once for the rest.
    /// </summary>
    /// <param name="manifest">The sheet's manifest.</param>
    /// <returns>The clip.</returns>
    public static SpriteClip For(SpriteSheetManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (!manifest.IsLooping)
        {
            return Once;
        }

        return manifest.IdleFrame > 0 && manifest.IdleHoldMs > 0f ? IdleCycle : Loop;
    }

    /// <summary>
    /// Gets a named segment, played once.
    /// </summary>
    /// <param name="segment">The segment's name in the manifest.</param>
    /// <returns>The clip.</returns>
    public static SpriteClip Play(string segment)
    {
        ArgumentException.ThrowIfNullOrEmpty(segment);
        return new() { Mode = SpriteClipMode.Segment, Segment = segment };
    }

    /// <summary>
    /// Gets the frames before a named segment, played once, running into the segment looping.
    /// </summary>
    /// <param name="loopSegment">The looping segment's name in the manifest.</param>
    /// <returns>The clip.</returns>
    public static SpriteClip IntroThenLoop(string loopSegment)
    {
        ArgumentException.ThrowIfNullOrEmpty(loopSegment);
        return new() { Mode = SpriteClipMode.IntroThenLoop, Segment = loopSegment };
    }

    /// <summary>
    /// Gets a range of frames, played once.
    /// </summary>
    /// <param name="first">The first frame, zero-based.</param>
    /// <param name="last">The last frame, zero-based and inclusive.</param>
    /// <param name="reversed">Whether it plays from the last frame to the first.</param>
    /// <returns>The clip.</returns>
    public static SpriteClip Range(int first, int last, bool reversed = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfLessThan(last, first);
        return new() { Mode = SpriteClipMode.Range, First = first, Last = last, IsReversed = reversed };
    }

    /// <summary>
    /// Gets this clip played faster (or slower) than its sheet's own speed.
    /// </summary>
    /// <param name="rate">How many times the sheet's own speed: above 0; 1 is the sheet's own.</param>
    /// <returns>The clip.</returns>
    public SpriteClip Faster(double rate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);

        // The sheet's own speed is stored as the default, so a clip at rate 1 is the clip itself.
        return this with { Rate = rate is > 1 or < 1 ? rate : 0 };
    }
}
