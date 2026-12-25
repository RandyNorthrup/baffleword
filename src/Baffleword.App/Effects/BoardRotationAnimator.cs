// <copyright file="BoardRotationAnimator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;
using Avalonia.Media;
using Baffleword.Core.Models;
using Baffleword.Fx;

/// <summary>
/// Plays the board's quarter turns. The board layout moves every tile to its new cell at once; this swings each tile
/// from where it was drawn to that cell along a circle around the board's center, frame by frame on a
/// <see cref="TranslateTransform"/> of the tile's container, so the letters stay upright the whole way. A new turn
/// during a turn carries on from the angle the board is drawn at. Reduced motion (replayed by the broadcaster when it
/// joins) makes every turn instant. UI thread only.
/// </summary>
public sealed class BoardRotationAnimator : IFxCommandSink
{
    /// <summary>The default length of one turn.</summary>
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMilliseconds(320);

    private readonly Func<int, IReadOnlyList<Visual>> _targets;
    private readonly Action<Action<TimeSpan>> _requestFrame;
    private readonly Action<TimeSpan> _onFrame;
    private int _rows = 4;
    private int _columns = 4;
    private double _cellSize;
    private double _fromDegrees;
    private TimeSpan? _start;
    private TimeProvider? _timeProvider;
    private bool _frameRequested;
    private bool _held;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardRotationAnimator"/> class.
    /// </summary>
    /// <param name="targets">
    /// Returns the visuals that make up a tile (its face and letter containers) for a logical row-major tile index.
    /// Each gets a <see cref="TranslateTransform"/> render transform of its own.
    /// </param>
    /// <param name="requestFrame">Asks for a callback on the next animation frame, with the frame time.</param>
    public BoardRotationAnimator(Func<int, IReadOnlyList<Visual>> targets, Action<Action<TimeSpan>> requestFrame)
    {
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));
        _requestFrame = requestFrame ?? throw new ArgumentNullException(nameof(requestFrame));
        _onFrame = OnFrame;
    }

    /// <summary>Gets the effect events the animator receives: none; it only follows the reduced-motion preference.</summary>
    public static IReadOnlySet<FxCommandKind> Effects { get; } = new HashSet<FxCommandKind>();

    /// <summary>Gets or sets the length of one turn.</summary>
    public TimeSpan Duration { get; set; } = DefaultDuration;

    /// <summary>
    /// Gets or sets the clock turns run on, or <see langword="null"/> (the default) for the animation frames' own time.
    /// The board view sets it to its effect layers' clock (<see cref="Fx.Avalonia.FxLayer.TimeProviderProperty"/>).
    /// Changing it ends a turn at once.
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
                _timeProvider = value;
                if (IsTurning)
                {
                    Snap();
                }
            }
        }
    }

    /// <summary>Gets a value indicating whether reduced motion is on, which makes turns instant.</summary>
    public bool ReducedMotion { get; private set; }

    /// <summary>Gets the angle the board's layout is at, clockwise in degrees.</summary>
    public double TargetDegrees { get; private set; }

    /// <summary>Gets the angle the board is drawn at, clockwise in degrees.</summary>
    public double VisualDegrees { get; private set; }

    /// <summary>Gets a value indicating whether a turn is playing.</summary>
    public bool IsTurning => Math.Abs(TargetDegrees - VisualDegrees) > 0.001;

    /// <summary>Gets the number of turns started since creation, for diagnostics and tests.</summary>
    public int TurnsStarted { get; private set; }

    /// <summary>
    /// Tells the animator the board's size and cell edge, so tiles swing around the right center. Call after layout.
    /// </summary>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="cellSize">The edge length of one cell.</param>
    public void Configure(int rows, int columns, double cellSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        _rows = rows;
        _columns = columns;
        _cellSize = Math.Max(0, cellSize);
    }

    /// <summary>
    /// Turns the board to a total number of clockwise quarter turns (the round's rotation count), animating from the
    /// angle it is drawn at.
    /// </summary>
    /// <param name="quarterTurns">The total quarter turns.</param>
    public void TurnTo(int quarterTurns)
    {
        double target = quarterTurns * BoardRotation.DegreesPerQuarterTurn;
        if (Math.Abs(target - TargetDegrees) < 0.001)
        {
            return;
        }

        _fromDegrees = VisualDegrees;
        TargetDegrees = target;
        TurnsStarted++;
        _held = false;
        if (ReducedMotion || Duration <= TimeSpan.Zero || _cellSize <= 0)
        {
            Snap();
            return;
        }

        _start = null;
        Apply();
        RequestFrame();
    }

    /// <summary>
    /// Starts over from an unturned board, without animating (a new round).
    /// </summary>
    public void Reset()
    {
        TargetDegrees = 0;
        _fromDegrees = 0;
        Snap();
    }

    /// <summary>
    /// Ends any turn at once with the tiles in their cells.
    /// </summary>
    public void Snap()
    {
        VisualDegrees = TargetDegrees;
        _start = null;
        _frameRequested = false;
        _held = false;
        Apply();
    }

    /// <inheritdoc/>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command is SetReducedMotionCommand motion)
        {
            ReducedMotion = motion.IsEnabled;
            if (motion.IsEnabled)
            {
                Snap();
            }
        }
    }

    /// <summary>
    /// Holds the current turn at a point of its motion and stops the frame loop, so a capture shows exactly that
    /// moment. <see cref="Snap"/> or a new turn releases it.
    /// </summary>
    /// <param name="progress">The linear progress through the turn, from 0 to 1.</param>
    internal void HoldAt(double progress)
    {
        _held = true;
        _frameRequested = false;
        VisualDegrees = _fromDegrees + ((TargetDegrees - _fromDegrees) * BoardRotationMotion.Ease(progress));
        Apply();
    }

    private void RequestFrame()
    {
        if (_frameRequested || _held || !IsTurning)
        {
            return;
        }

        _frameRequested = true;
        _requestFrame(_onFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        if (!_frameRequested || _held)
        {
            return;
        }

        _frameRequested = false;
        TimeSpan now = _timeProvider?.GetElapsedTime(0) ?? time;
        _start ??= now;
        double progress = (now - _start.Value) / Duration;
        if (progress >= 1.0)
        {
            Snap();
            return;
        }

        VisualDegrees = _fromDegrees + ((TargetDegrees - _fromDegrees) * BoardRotationMotion.Ease(progress));
        Apply();
        RequestFrame();
    }

    private void Apply()
    {
        int tiles = _rows * _columns;
        for (int index = 0; index < tiles; index++)
        {
            (double x, double y) = _cellSize > 0
                ? BoardRotationMotion.Offset(index / _columns, index % _columns, _rows, _columns, _cellSize, VisualDegrees, TargetDegrees)
                : (0.0, 0.0);
            foreach (Visual visual in _targets(index))
            {
                if (visual.RenderTransform is not TranslateTransform translate)
                {
                    translate = new TranslateTransform();
                    visual.RenderTransform = translate;
                }

                translate.X = x;
                translate.Y = y;
            }
        }
    }
}
