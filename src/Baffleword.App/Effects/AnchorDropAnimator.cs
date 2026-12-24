// <copyright file="AnchorDropAnimator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;
using Avalonia.Media;

/// <summary>
/// Drops the Anchor's chain border into place: the art's drop (its transform curve, 18 frames at 18 fps, about 1 s),
/// played on the border's own transform and opacity. It falls from a little larger than the tray, fading in, squashes as
/// it lands and settles where it holds. Its first scale is cut down so the border never reaches above the line it is given
/// (the HUD's bottom, so the drop never covers the clock); without the room, it doesn't grow at all. The art's flash at
/// the impact is left out: no flash, so nothing for the flash limit to refuse. Under reduced motion there is no drop: the
/// border holds at once. UI thread only.
/// </summary>
public sealed class AnchorDropAnimator
{
    /// <summary>How long the drop lasts.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(18 / Fps);

    private const double Fps = 18;

    // The art's curve (anchor_chain_drop's transform_curve): the scale round the board's center, the nudge down in frame
    // pixels and the opacity, frame by frame.
    private static readonly (double Scale, double Down, double Opacity)[] _curve =
    [
        (1.22, 0, 0.25), (1.2155, 0, 0.5), (1.202, 0, 0.75), (1.1796, 0, 1), (1.1482, 0, 1), (1.1078, 0, 1),
        (1.0584, 0, 1), (1, 0, 1), (0.975, 4, 1), (1.012, -1, 1), (0.996, 0, 1), (1, 0, 1),
        (1, 0, 1), (1, 0, 1), (1, 0, 1), (1, 0, 1), (1, 0, 1), (1, 0, 1),
    ];

    private static readonly double _largest = _curve.Max(frame => frame.Scale);

    private readonly Action<Action<TimeSpan>> _requestFrame;
    private readonly Action<TimeSpan> _onFrame;
    private Visual? _target;
    private ScaleTransform? _scale;
    private TranslateTransform? _nudge;
    private double _grow;
    private double _artScale;
    private TimeSpan? _start;
    private bool _frameRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnchorDropAnimator"/> class.
    /// </summary>
    /// <param name="requestFrame">Asks for a callback on the next animation frame, with the frame time.</param>
    public AnchorDropAnimator(Action<Action<TimeSpan>> requestFrame)
    {
        _requestFrame = requestFrame ?? throw new ArgumentNullException(nameof(requestFrame));
        _onFrame = OnFrame;
    }

    /// <summary>
    /// Gets or sets the clock the drop runs on, or <see langword="null"/> for the animation frames' own time; the board
    /// view gives it its effect layers' clock.
    /// </summary>
    public TimeProvider? TimeProvider { get; set; }

    /// <summary>Gets a value indicating whether a drop is playing.</summary>
    public bool IsPlaying => _target is not null;

    /// <summary>Gets how many animation frames the drops have run, for tests.</summary>
    public int FramesRun { get; private set; }

    /// <summary>
    /// Gets the largest scale a drop may take so a border filling <paramref name="border"/> stays below <paramref name="ceiling"/>:
    /// the art's own 1.22 when there is room, down to 1 (no growth) when there is none.
    /// </summary>
    /// <param name="border">The border's rectangle at rest.</param>
    /// <param name="ceiling">The line it must stay below, in the same coordinates.</param>
    /// <returns>The scale.</returns>
    public static double LargestScale(Rect border, double ceiling)
    {
        double half = border.Height / 2;
        if (half <= 0)
        {
            return 1;
        }

        double room = border.Top - ceiling;
        return Math.Clamp(1 + (room / half), 1, _largest);
    }

    /// <summary>
    /// Drops a border into place.
    /// </summary>
    /// <param name="target">The border; its render transform becomes the drop's, round its center.</param>
    /// <param name="largestScale">The largest scale it may take (<see cref="LargestScale"/>).</param>
    /// <param name="artScale">The art's scale on screen, for the nudge at the impact.</param>
    public void Play(Visual target, double largestScale, double artScale)
    {
        ArgumentNullException.ThrowIfNull(target);
        Stop();
        _target = target;
        _scale = new ScaleTransform();
        _nudge = new TranslateTransform();
        target.RenderTransformOrigin = RelativePoint.Center;
        target.RenderTransform = new TransformGroup { Children = { _scale, _nudge } };
        _grow = (Math.Clamp(largestScale, 1, _largest) - 1) / (_largest - 1);
        _artScale = artScale;
        _start = null;
        Apply(0);
        _frameRequested = true;
        _requestFrame(_onFrame);
    }

    /// <summary>Ends a drop at once, the border where it holds.</summary>
    public void Stop()
    {
        if (_target is { } target)
        {
            target.RenderTransform = null;
            target.Opacity = 1;
        }

        _target = null;
        _scale = null;
        _nudge = null;
        _frameRequested = false;
    }

    private void OnFrame(TimeSpan time)
    {
        if (!_frameRequested || _target is null)
        {
            return;
        }

        _frameRequested = false;
        FramesRun++;
        TimeSpan now = TimeProvider?.GetElapsedTime(0) ?? time;
        _start ??= now;
        int frame = (int)((now - _start.Value).TotalSeconds * Fps);
        if (frame >= _curve.Length)
        {
            Stop();
            return;
        }

        Apply(frame);
        _frameRequested = true;
        _requestFrame(_onFrame);
    }

    private void Apply(int frame)
    {
        (double scale, double down, double opacity) = _curve[Math.Clamp(frame, 0, _curve.Length - 1)];
        double shown = 1 + ((scale - 1) * _grow);
        _scale!.ScaleX = shown;
        _scale.ScaleY = shown;
        _nudge!.Y = down * _artScale;
        _target!.Opacity = opacity;
    }
}
