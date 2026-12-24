// <copyright file="SpriteSheetPlayerDiagnostics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;

/// <summary>
/// What a <see cref="SpriteSheetPlayer"/> drew, written on the render thread and readable from any thread: the last
/// frame and crossfade, the play time it was drawn at, the frames drawn, whether it still holds a sheet, and the last
/// error.
/// </summary>
public sealed class SpriteSheetPlayerDiagnostics
{
    private const int None = -1;

    private long _framesDrawn;
    private long _lastElapsedTicks;
    private int _lastFrame = None;
    private int _lastNext = None;
    private int _lastBlendPermille;
    private int _holdsSheet;
    private int _renderThreadId;
    private Exception? _lastError;

    /// <summary>Gets the number of frames drawn.</summary>
    public long FramesDrawn => Interlocked.Read(ref _framesDrawn);

    /// <summary>Gets the frame drawn last, or <see langword="null"/> before the first.</summary>
    public int? LastFrame => Volatile.Read(ref _lastFrame) is int frame and not None ? frame : null;

    /// <summary>Gets the last drawn frame and its crossfade, or <see langword="null"/> before the first.</summary>
    public SpriteFrame? LastSpriteFrame => LastFrame is int frame
        ? new SpriteFrame(frame, Volatile.Read(ref _lastNext), Volatile.Read(ref _lastBlendPermille) / 1000f)
        : null;

    /// <summary>Gets the play time of the clip when the last frame was drawn.</summary>
    public TimeSpan LastElapsed => TimeSpan.FromTicks(Interlocked.Read(ref _lastElapsedTicks));

    /// <summary>Gets a value indicating whether the render thread holds a sheet (it lets go when the player leaves the tree).</summary>
    public bool HoldsSheet => Volatile.Read(ref _holdsSheet) != 0;

    /// <summary>Gets the managed thread that drew the last frame.</summary>
    public int RenderThreadId => Volatile.Read(ref _renderThreadId);

    /// <summary>Gets the cost of the player's recent frames: how long each took to draw, and what it allocated.</summary>
    public FrameSamples Frames { get; } = new();

    /// <summary>Gets the error that stopped the player, if any.</summary>
    public Exception? LastError => Volatile.Read(ref _lastError);

    /// <summary>
    /// Records a drawn frame.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="elapsed">The clip's play time.</param>
    /// <param name="startTimestamp">The <see cref="System.Diagnostics.Stopwatch"/> timestamp at which the draw started.</param>
    /// <param name="allocated">The bytes the render thread allocated while drawing it.</param>
    internal void RecordFrame(SpriteFrame frame, TimeSpan elapsed, long startTimestamp, long allocated)
    {
        Volatile.Write(ref _renderThreadId, Environment.CurrentManagedThreadId);
        Volatile.Write(ref _lastNext, frame.Next);
        Volatile.Write(ref _lastBlendPermille, (int)MathF.Round(frame.Blend * 1000f));
        Volatile.Write(ref _lastFrame, frame.Frame);
        Interlocked.Exchange(ref _lastElapsedTicks, elapsed.Ticks);
        Frames.Record(startTimestamp, allocated);
        Interlocked.Increment(ref _framesDrawn);
    }

    /// <summary>
    /// Records whether the render thread holds a sheet.
    /// </summary>
    /// <param name="holds">Whether it does.</param>
    internal void RecordSheet(bool holds) => Volatile.Write(ref _holdsSheet, holds ? 1 : 0);

    /// <summary>
    /// Records the error that stopped the player.
    /// </summary>
    /// <param name="error">The error.</param>
    internal void RecordError(Exception error) => Volatile.Write(ref _lastError, error);
}
