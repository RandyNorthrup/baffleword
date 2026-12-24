// <copyright file="ArcadeBoardAnimator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;

/// <summary>
/// Plays the Arcade board's changes on screen (<see cref="ArcadeCascadePlanner"/>): each frame it poses every moving
/// tile's face and letter (their translate and scale transforms, and their opacities) at the time since its change. It
/// runs on the host's clock when one is given (render tests step it), otherwise on the system clock, and asks for frames
/// only while something moves. A change that comes while another still plays takes over the tiles it moves and leaves
/// the others to finish; tiles it can't find yet (still being laid out) are posed as soon as they appear. A tile's
/// motions in one change play together, composed into one pose (a spinner turning as the board turns slides and flips).
/// </summary>
public sealed class ArcadeBoardAnimator
{
    private readonly Func<int, (Visual? Face, Visual? Letter)> _visuals;
    private readonly Action<Action<TimeSpan>> _requestFrame;
    private readonly Action<TimeSpan> _onFrame;
    private readonly List<(ArcadeTileMotion Motion, long StartedAt)> _playing = [];
    private readonly Dictionary<int, (ArcadeTilePose Pose, bool Ended)> _poses = [];
    private bool _frameRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeBoardAnimator"/> class.
    /// </summary>
    /// <param name="visuals">Finds a tile's face and letter by its id.</param>
    /// <param name="requestFrame">Asks for the next animation frame (the top level's).</param>
    public ArcadeBoardAnimator(Func<int, (Visual? Face, Visual? Letter)> visuals, Action<Action<TimeSpan>> requestFrame)
    {
        _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
        _requestFrame = requestFrame ?? throw new ArgumentNullException(nameof(requestFrame));
        _onFrame = OnFrame;
    }

    /// <summary>Gets or sets the clock motions are timed on; the system clock when <see langword="null"/>.</summary>
    public TimeProvider? TimeProvider { get; set; }

    /// <summary>Gets the motions still playing.</summary>
    public ImmutableArray<ArcadeTileMotion> Motions => [.. _playing.Select(item => item.Motion)];

    /// <summary>Gets a value indicating whether anything still moves.</summary>
    public bool IsPlaying => _playing.Count > 0;

    /// <summary>Gets the number of changes played.</summary>
    public int ChangesPlayed { get; private set; }

    private TimeProvider Clock => TimeProvider ?? TimeProvider.System;

    /// <summary>
    /// Plays a board change: its motions start now, and their first pose is applied at once, so a new tile never shows
    /// in its resting place before it drops.
    /// </summary>
    /// <param name="motions">The motions.</param>
    public void Play(ImmutableArray<ArcadeTileMotion> motions)
    {
        if (motions.IsDefaultOrEmpty)
        {
            return;
        }

        var moved = new HashSet<int>(motions.Select(motion => motion.TileId));
        _playing.RemoveAll(item => moved.Contains(item.Motion.TileId));
        long now = Clock.GetTimestamp();
        foreach (ArcadeTileMotion motion in motions)
        {
            _playing.Add((motion, now));
        }

        PoseAll(removeEnded: false);
        ChangesPlayed++;
        RequestFrame();
    }

    /// <summary>
    /// Stops at once, leaving every tile at rest.
    /// </summary>
    public void Stop()
    {
        foreach ((ArcadeTileMotion motion, _) in _playing)
        {
            (Visual? face, Visual? letter) = _visuals(motion.TileId);
            Pose(face, 0, 0, 1, 1);
            Pose(letter, 0, 0, 1, 1);
        }

        _playing.Clear();
        _frameRequested = false;
    }

    private static void Pose(Visual? visual, double offsetX, double offsetY, double scale, double opacity)
    {
        if (visual is null)
        {
            return;
        }

        visual.Opacity = opacity;
        if (visual.RenderTransform is not TransformGroup group)
        {
            return;
        }

        foreach (Transform transform in group.Children)
        {
            switch (transform)
            {
                case ScaleTransform s:
                    s.ScaleX = scale;
                    s.ScaleY = scale;
                    break;
                case TranslateTransform t:
                    t.X = offsetX;
                    t.Y = offsetY;
                    break;
                default:
                    break;
            }
        }
    }

    // Poses every moving tile: each tile's motions composed into one pose (their offsets added, their scales and
    // opacities multiplied), so one motion never overwrites another's. A tile's motions leave together once all of
    // them have ended, so one that ended away from rest (a pop's last, empty pose) still holds while another plays.
    private void PoseAll(bool removeEnded)
    {
        _poses.Clear();
        foreach ((ArcadeTileMotion motion, long startedAt) in _playing)
        {
            double seconds = Clock.GetElapsedTime(startedAt).TotalSeconds;
            ArcadeTilePose pose = motion.At(seconds);
            bool ended = seconds >= motion.End;
            _poses[motion.TileId] = _poses.TryGetValue(motion.TileId, out (ArcadeTilePose Pose, bool Ended) sofar)
                ? (sofar.Pose.With(pose), sofar.Ended && ended)
                : (pose, ended);
        }

        foreach ((int tileId, (ArcadeTilePose pose, _)) in _poses)
        {
            (Visual? face, Visual? letter) = _visuals(tileId);
            Pose(face, pose.OffsetX, pose.OffsetY, pose.Scale, pose.Opacity);
            Pose(letter, pose.OffsetX, pose.OffsetY, pose.Scale, pose.Opacity * pose.LetterOpacity);
        }

        for (int i = _playing.Count - 1; removeEnded && i >= 0; i--)
        {
            if (_poses[_playing[i].Motion.TileId].Ended)
            {
                _playing.RemoveAt(i);
            }
        }
    }

    private void RequestFrame()
    {
        if (_frameRequested || _playing.Count == 0)
        {
            return;
        }

        _frameRequested = true;
        _requestFrame(_onFrame);
    }

    private void OnFrame(TimeSpan frameTime)
    {
        if (!_frameRequested)
        {
            return;
        }

        _frameRequested = false;
        PoseAll(removeEnded: true);
        RequestFrame();
    }
}
