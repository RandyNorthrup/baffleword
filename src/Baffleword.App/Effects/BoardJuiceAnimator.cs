// <copyright file="BoardJuiceAnimator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;
using Baffleword.Fx;

/// <summary>
/// Moves the real board tiles in response to the effect stream: it receives accepted and rejected words, and the
/// tiles a Cipher word revealed, like an effects layer, plans the motion with <see cref="TileJuicePlanner"/> and plays
/// it frame by frame on the tile visuals' <see cref="ScaleTransform"/> and <see cref="TranslateTransform"/>. Driving
/// the two transforms directly from animation-frame callbacks keeps the motion in step with the effects engine and
/// costs a few property sets per frame; the animator allocates nothing per frame. Reduced motion (replayed by the
/// broadcaster when it joins) plans nothing and stops anything running; pause, round end and leaving the screen stop it
/// too. UI thread only.
/// </summary>
/// <remarks>
/// A new motion replaces whatever its own tiles were still doing, so two motions never fight over a tile, and leaves
/// the other tiles' motions running: a Cipher reveal that follows an accepted word turns its tiles while the rest of
/// the word still hops. Each motion keeps its own clock, and its first keyframe applies at once, so a revealing tile is
/// edge-on before the next frame is drawn.
/// </remarks>
public sealed class BoardJuiceAnimator : IFxCommandSink
{
    private readonly Func<int, IReadOnlyList<Visual>> _targets;
    private readonly Action<Action<TimeSpan>> _requestFrame;
    private readonly Action<TimeSpan> _onFrame;
    private readonly List<Motion> _motions = [];
    private TimeProvider? _timeProvider;
    private bool _frameRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardJuiceAnimator"/> class.
    /// </summary>
    /// <param name="targets">
    /// Returns the visuals that make up a tile (its face and its letter) for a row-major tile index. Each needs a
    /// <see cref="TransformGroup"/> render transform holding a <see cref="ScaleTransform"/> and a
    /// <see cref="TranslateTransform"/>; other visuals are left alone.
    /// </param>
    /// <param name="requestFrame">Asks for a callback on the next animation frame, with the frame time.</param>
    public BoardJuiceAnimator(Func<int, IReadOnlyList<Visual>> targets, Action<Action<TimeSpan>> requestFrame)
    {
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));
        _requestFrame = requestFrame ?? throw new ArgumentNullException(nameof(requestFrame));
        _onFrame = OnFrame;
    }

    /// <summary>Gets the effect events the animator receives.</summary>
    public static IReadOnlySet<FxCommandKind> Effects { get; } = new HashSet<FxCommandKind>
    {
        FxCommandKind.WordAccepted,
        FxCommandKind.WordRejected,
        FxCommandKind.TilesRevealed,
    };

    /// <summary>Gets or sets the board layout used to map effect rectangles back to tiles.</summary>
    public FxBoardLayout Layout { get; set; } = FxBoardLayout.Empty;

    /// <summary>Gets a value indicating whether reduced motion is on.</summary>
    public bool ReducedMotion { get; private set; }

    /// <summary>
    /// Gets or sets the clock the motion runs on, or <see langword="null"/> (the default) for the animation frames' own
    /// time. The board view sets it to its effect layers' clock (<see cref="Fx.Avalonia.FxLayer.TimeProviderProperty"/>)
    /// so the tiles keep in step with the effects on any clock. Changing it puts the tiles at rest.
    /// </summary>
    public TimeProvider? TimeProvider
    {
        get
        {
            return _timeProvider;
        }

        set
        {
            if (!ReferenceEquals(value, _timeProvider))
            {
                Stop();
                _timeProvider = value;
            }
        }
    }

    /// <summary>Gets the number of tile visuals still moving.</summary>
    public int ActiveCount => _motions.Count;

    /// <summary>Gets the number of tile visual motions started since creation, for diagnostics and tests.</summary>
    public int MotionsStarted { get; private set; }

    /// <inheritdoc/>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case SetReducedMotionCommand motion:
                ReducedMotion = motion.IsEnabled;
                if (motion.IsEnabled)
                {
                    Stop();
                }

                break;
            case ClearEffectsCommand:
                Stop();
                break;
            case WordAcceptedCommand or WordRejectedCommand or TilesRevealedCommand:
                Play(TileJuicePlanner.Plan(command, Layout, ReducedMotion));
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Stops every running tile motion and puts the tiles back at rest.
    /// </summary>
    public void Stop()
    {
        foreach (Motion motion in _motions)
        {
            motion.Rest();
        }

        _motions.Clear();

        // A frame callback already requested for the stopped motion finds nothing pending and is ignored.
        _frameRequested = false;
    }

    private static bool TryGetTransforms(Visual visual, out ScaleTransform scale, out TranslateTransform translate)
    {
        scale = null!;
        translate = null!;
        if (visual.RenderTransform is not TransformGroup group)
        {
            return false;
        }

        foreach (Transform transform in group.Children)
        {
            switch (transform)
            {
                case ScaleTransform s:
                    scale = s;
                    break;
                case TranslateTransform t:
                    translate = t;
                    break;
                default:
                    break;
            }
        }

        return scale is not null && translate is not null;
    }

    private void Play(ImmutableArray<TileJuice> plan)
    {
        if (plan.IsDefaultOrEmpty)
        {
            return;
        }

        foreach (TileJuice juice in plan)
        {
            foreach (Visual visual in _targets(juice.TileIndex))
            {
                if (!TryGetTransforms(visual, out ScaleTransform scale, out TranslateTransform translate))
                {
                    continue;
                }

                // The new motion takes the tile over from whatever it was still doing.
                for (int i = _motions.Count - 1; i >= 0; i--)
                {
                    if (_motions[i].Moves(scale))
                    {
                        _motions[i].Rest();
                        _motions.RemoveAt(i);
                    }
                }

                var motion = new Motion(juice, scale, translate);
                motion.Apply(TimeSpan.Zero);
                _motions.Add(motion);
                MotionsStarted++;
            }
        }

        RequestFrame();
    }

    private void RequestFrame()
    {
        if (_frameRequested || _motions.Count == 0)
        {
            return;
        }

        _frameRequested = true;
        _requestFrame(_onFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        if (!_frameRequested)
        {
            return;
        }

        _frameRequested = false;
        TimeSpan now = _timeProvider?.GetElapsedTime(0) ?? time;
        for (int i = _motions.Count - 1; i >= 0; i--)
        {
            if (_motions[i].Advance(now))
            {
                _motions[i].Rest();
                _motions.RemoveAt(i);
            }
        }

        RequestFrame();
    }

    private sealed class Motion
    {
        private readonly TileJuice _juice;
        private readonly ScaleTransform _scale;
        private readonly TranslateTransform _translate;
        private readonly TimeSpan _end;
        private TimeSpan? _start;

        public Motion(TileJuice juice, ScaleTransform scale, TranslateTransform translate)
        {
            _juice = juice;
            _scale = scale;
            _translate = translate;
            _end = juice.Delay + juice.Duration;
        }

        public bool Moves(ScaleTransform scale) => ReferenceEquals(_scale, scale);

        /// <summary>
        /// Moves the tile to where it is at a frame time; the motion's clock starts on its first frame.
        /// </summary>
        /// <returns><see langword="true"/> once the motion has ended.</returns>
        public bool Advance(TimeSpan time)
        {
            _start ??= time;
            TimeSpan elapsed = time - _start.Value;
            Apply(elapsed);
            return elapsed >= _end;
        }

        /// <summary>
        /// Applies the motion at a time since it began.
        /// </summary>
        public void Apply(TimeSpan elapsed)
        {
            TileJuiceKeyframe frame = TileJuicePlanner.Sample(_juice, elapsed);
            _scale.ScaleX = frame.ScaleX;
            _scale.ScaleY = frame.ScaleY;
            _translate.X = frame.OffsetX;
        }

        public void Rest()
        {
            _scale.ScaleX = 1.0;
            _scale.ScaleY = 1.0;
            _translate.X = 0.0;
        }
    }
}
