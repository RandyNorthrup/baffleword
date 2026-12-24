// <copyright file="SpriteSheetPlayerHandler.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;
using global::Avalonia;
using global::Avalonia.Media;
using global::Avalonia.Rendering.Composition;
using global::Avalonia.Skia;
using SkiaSharp;

/// <summary>
/// Draws a <see cref="SpriteSheetPlayer"/>'s clip inside Avalonia's compositor. Every member runs on the render thread:
/// what to play arrives through <see cref="OnMessage"/>, and the handler ticks with animation-frame callbacks only while
/// the clip moves (a still frame costs nothing after it is drawn). The clip's play time is the clock's time since its
/// first drawn frame: the host's clock when it gives one, else the compositor's.
/// </summary>
internal sealed class SpriteSheetPlayerHandler : CompositionCustomVisualHandler
{
    /// <summary>The message that tells the handler to let go of its sheet (the player left the visual tree).</summary>
    internal static readonly object ShutdownMessage = new();

    private readonly SpriteSheetPlayerDiagnostics _diagnostics;
    private readonly Action<SpriteMarkers> _onMarkers;
    private readonly Action _onFinished;
    private SpriteSheet? _sheet;
    private SpriteTimeline? _timeline;
    private TimeProvider? _clock;
    private TimeSpan? _startedAt;
    private TimeSpan? _previous;
    private bool _finishedReported;
    private bool _isTicking;
    private bool _isFaulted;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteSheetPlayerHandler"/> class.
    /// </summary>
    /// <param name="diagnostics">The diagnostics to write.</param>
    /// <param name="clock">The clock the clip plays by, or <see langword="null"/> for the compositor's.</param>
    /// <param name="onMarkers">Called on the render thread with the markers each frame crosses.</param>
    /// <param name="onFinished">Called on the render thread once a one-shot has played through.</param>
    public SpriteSheetPlayerHandler(SpriteSheetPlayerDiagnostics diagnostics, TimeProvider? clock, Action<SpriteMarkers> onMarkers, Action onFinished)
    {
        _diagnostics = diagnostics;
        _clock = clock;
        _onMarkers = onMarkers;
        _onFinished = onFinished;
    }

    private bool IsAnimating => _timeline is { IsStill: false } timeline && _sheet is not null
        && (timeline.IsLooping ? !timeline.IsReducedMotion : !_finishedReported);

    /// <inheritdoc/>
    public override void OnMessage(object message)
    {
        if (ReferenceEquals(message, ShutdownMessage))
        {
            _sheet = null;
            _timeline = null;
            _isTicking = false;
            _diagnostics.RecordSheet(false);
            return;
        }

        if (message is FxClockMessage clock)
        {
            // The clip starts over on the new clock, so the change never reads as a jump.
            _clock = clock.Clock;
            Restart();
            return;
        }

        if (message is SpritePlayMessage play)
        {
            // A loop whose rate alone changes (a bomb's fuse in its last seconds) goes on from its phase; any other
            // change starts the clip over.
            TimeSpan? phase = RateOnlyChange(play) is { } rates ? Scale(ElapsedNow(), rates.Old, rates.New) : null;
            _sheet = play.Sheet;
            _timeline = play.Timeline;
            _diagnostics.RecordSheet(_sheet is not null);
            if (phase is { } elapsed)
            {
                GoOnFrom(elapsed);
            }
            else
            {
                Restart();
            }
        }
    }

    /// <inheritdoc/>
    public override void OnAnimationFrameUpdate()
    {
        if (_isFaulted || !IsAnimating)
        {
            _isTicking = false;
            Invalidate();
            return;
        }

        Invalidate();
        RegisterForNextAnimationFrameUpdate();
    }

    /// <inheritdoc/>
    public override Rect GetRenderBounds()
    {
        Rect bounds = base.GetRenderBounds();
        if (_sheet is null)
        {
            return bounds;
        }

        Vector size = EffectiveSize;
        SKRect placed = _sheet.PlacementOnTile(new SKRect(0f, 0f, (float)size.X, (float)size.Y));
        return bounds.Union(new Rect(placed.Left, placed.Top, placed.Width, placed.Height));
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in an optional sprite must never take down the compositor or the game; the player stops and reports the error.")]
    public override void OnRender(ImmediateDrawingContext drawingContext)
    {
        if (_isFaulted || _sheet is null || _timeline is null)
        {
            return;
        }

        ISkiaSharpApiLeaseFeature? leaseFeature = drawingContext.TryGetFeature<ISkiaSharpApiLeaseFeature>();
        if (leaseFeature is null)
        {
            return;
        }

        try
        {
            using ISkiaSharpApiLease lease = leaseFeature.Lease();
            Draw(lease.SkCanvas, lease.GrContext, _sheet, _timeline);
        }
        catch (Exception ex)
        {
            _isFaulted = true;
            _isTicking = false;
            _diagnostics.RecordError(ex);
        }
    }

    // A clip's rate as a number: a stored rate of 0 is the sheet's own speed.
    private static double RateOf(SpriteClip clip) => clip.Rate > 0 ? clip.Rate : 1;

    private static TimeSpan Scale(TimeSpan elapsed, double oldRate, double newRate) =>
        TimeSpan.FromTicks((long)Math.Round(elapsed.Ticks * oldRate / newRate));

    private void Draw(SKCanvas canvas, GRRecordingContext? gpu, SpriteSheet sheet, SpriteTimeline timeline)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        TimeSpan now = _clock?.GetElapsedTime(0) ?? CompositionNow;
        _startedAt ??= now;
        TimeSpan elapsed = now - _startedAt.Value;
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        Vector size = EffectiveSize;
        SpriteFrame frame = timeline.At(elapsed);
        sheet.PrepareFor(gpu);
        sheet.Draw(canvas, frame, sheet.PlacementOnTile(new SKRect(0f, 0f, (float)size.X, (float)size.Y)));
        _diagnostics.RecordFrame(frame, elapsed, start, GC.GetAllocatedBytesForCurrentThread() - allocated);

        SpriteMarkers crossed = timeline.Crossed(_previous, elapsed);
        _previous = elapsed;
        if (crossed != SpriteMarkers.None)
        {
            _onMarkers(crossed);
        }

        if (!_finishedReported && timeline.IsFinished(elapsed))
        {
            _finishedReported = true;
            _onFinished();
        }

        if (IsAnimating)
        {
            StartTicking();
        }
    }

    // The old and new rates when the same sheet's loop, already playing and moving, changes its rate and nothing else.
    private (double Old, double New)? RateOnlyChange(SpritePlayMessage play)
    {
        if (_startedAt is null || _sheet is null || !ReferenceEquals(play.Sheet, _sheet)
            || _timeline is not { IsLooping: true, IsStill: false } current || play.Timeline is not { IsLooping: true } next
            || next.IsReducedMotion != current.IsReducedMotion || current.Clip.Equals(next.Clip)
            || !(current.Clip with { Rate = 0 }).Equals(next.Clip with { Rate = 0 }))
        {
            return null;
        }

        return (RateOf(current.Clip), RateOf(next.Clip));
    }

    // The clip's play time now, as the next frame would draw it.
    private TimeSpan ElapsedNow()
    {
        TimeSpan elapsed = (_clock?.GetElapsedTime(0) ?? CompositionNow) - (_startedAt ?? TimeSpan.Zero);
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    // Goes on from a play time, as if the clip had always played at its new rate: no frame jumps, and no marker fires
    // again.
    private void GoOnFrom(TimeSpan elapsed)
    {
        _startedAt = (_clock?.GetElapsedTime(0) ?? CompositionNow) - elapsed;
        _previous = elapsed;
        _isFaulted = false;
        Invalidate();
        if (IsAnimating)
        {
            StartTicking();
        }
    }

    private void Restart()
    {
        _startedAt = null;
        _previous = null;
        _finishedReported = false;
        _isFaulted = false;
        Invalidate();
        if (IsAnimating)
        {
            StartTicking();
        }
    }

    private void StartTicking()
    {
        if (_isTicking)
        {
            return;
        }

        _isTicking = true;
        RegisterForNextAnimationFrameUpdate();
    }
}
