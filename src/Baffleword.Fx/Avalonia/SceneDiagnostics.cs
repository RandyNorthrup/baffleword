// <copyright file="SceneDiagnostics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using System.Diagnostics;
using Baffleword.Fx.Engine;

/// <summary>
/// Counters a living scene writes on the render thread and anyone can read: frames drawn and their cost, whether the
/// last frame drifted, the ambient particles alive, the drift offset, and errors.
/// </summary>
public sealed class SceneDiagnostics
{
    /// <summary>The number of recent frames whose cost is kept for <see cref="RecentFrameMilliseconds"/>.</summary>
    public const int RecentFrameCount = 240;

    private const int Unknown = -1;

    private readonly object _gate = new();
    private readonly double[] _frameMilliseconds = new double[RecentFrameCount];
    private readonly long[] _frameAllocations = new long[RecentFrameCount];
    private int _frameCursor;
    private int _frameSamples;
    private long _framesRendered;
    private long _scenesReceived;
    private long _leasesReleased;
    private long _compositesBuilt;
    private int _particleCount;
    private int _paintingWidth;
    private int _drifting;
    private int _quality = Unknown;
    private int _hasTextures;
    private float _driftX;
    private float _driftY;
    private Exception? _lastError;

    /// <summary>Gets the number of frames drawn.</summary>
    public long FramesRendered => Interlocked.Read(ref _framesRendered);

    /// <summary>Gets the number of scenes the render thread received.</summary>
    public long ScenesReceived => Interlocked.Read(ref _scenesReceived);

    /// <summary>Gets the number of texture leases the render thread let go of.</summary>
    public long LeasesReleased => Interlocked.Read(ref _leasesReleased);

    /// <summary>Gets the number of times the composed picture was built.</summary>
    public long CompositesBuilt => Interlocked.Read(ref _compositesBuilt);

    /// <summary>Gets the live ambient particle count after the last frame.</summary>
    public int ParticleCount => Volatile.Read(ref _particleCount);

    /// <summary>Gets the width in source pixels of the painting received by the renderer.</summary>
    public int PaintingWidth => Volatile.Read(ref _paintingWidth);

    /// <summary>Gets a value indicating whether the last frame drew the parallax drift.</summary>
    public bool Drifted => Volatile.Read(ref _drifting) != 0;

    /// <summary>Gets a value indicating whether the last frame had a scene to draw.</summary>
    public bool HasTextures => Volatile.Read(ref _hasTextures) != 0;

    /// <summary>Gets the resolved quality tier, or <see langword="null"/> before the first frame.</summary>
    public FxQuality? Quality => Volatile.Read(ref _quality) is int value and not Unknown ? (FxQuality)value : null;

    /// <summary>Gets the drift offset of the last frame, in device-independent pixels.</summary>
    public FxPoint LastDrift
    {
        get
        {
            lock (_gate)
            {
                return new FxPoint(_driftX, _driftY);
            }
        }
    }

    /// <summary>Gets the error that stopped the scene drawing, if any; the screen keeps working without it.</summary>
    public Exception? LastError => Volatile.Read(ref _lastError);

    /// <summary>
    /// Gets the cost of the recent frames (drawing the scene and its particles), oldest first, in milliseconds.
    /// </summary>
    /// <returns>A copy of the samples.</returns>
    public double[] RecentFrameMilliseconds() => Snapshot(_frameMilliseconds);

    /// <summary>
    /// Gets the bytes the render thread allocated in each recent frame, oldest first.
    /// </summary>
    /// <returns>A copy of the samples.</returns>
    public long[] RecentFrameAllocations() => Snapshot(_frameAllocations);

    /// <summary>
    /// Forgets the recent frame samples, so a measurement starts clean.
    /// </summary>
    public void ResetFrameSamples()
    {
        lock (_gate)
        {
            _frameCursor = 0;
            _frameSamples = 0;
        }
    }

    /// <summary>Records a scene received on the render thread.</summary>
    /// <param name="width">Width of the selected painting, or zero for an empty scene.</param>
    internal void RecordScene(int width)
    {
        Volatile.Write(ref _paintingWidth, width);
        Interlocked.Increment(ref _scenesReceived);
    }

    /// <summary>Records a lease let go on the render thread.</summary>
    internal void RecordLeaseReleased() => Interlocked.Increment(ref _leasesReleased);

    /// <summary>
    /// Records a drawn frame.
    /// </summary>
    /// <param name="start">The <see cref="Stopwatch"/> timestamp at which the frame started.</param>
    /// <param name="allocated">The bytes allocated while drawing it.</param>
    /// <param name="frame">What the frame drew.</param>
    internal void RecordFrame(long start, long allocated, in SceneFrameRecord frame)
    {
        double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Volatile.Write(ref _particleCount, frame.Particles);
        Volatile.Write(ref _drifting, frame.Drifted ? 1 : 0);
        Volatile.Write(ref _hasTextures, frame.HasTextures ? 1 : 0);
        Volatile.Write(ref _quality, (int)frame.Quality);
        Interlocked.Exchange(ref _compositesBuilt, frame.CompositesBuilt);
        lock (_gate)
        {
            _driftX = frame.Drift.X;
            _driftY = frame.Drift.Y;
            _frameMilliseconds[_frameCursor] = milliseconds;
            _frameAllocations[_frameCursor] = allocated;
            _frameCursor = (_frameCursor + 1) % RecentFrameCount;
            _frameSamples = Math.Min(RecentFrameCount, _frameSamples + 1);
        }

        Interlocked.Increment(ref _framesRendered);
    }

    /// <summary>
    /// Records the error that stopped the scene drawing.
    /// </summary>
    /// <param name="error">The error.</param>
    internal void RecordError(Exception error) => Volatile.Write(ref _lastError, error);

    private T[] Snapshot<T>(T[] ring)
    {
        lock (_gate)
        {
            var copy = new T[_frameSamples];
            int start = (_frameCursor - _frameSamples + RecentFrameCount) % RecentFrameCount;
            for (int i = 0; i < _frameSamples; i++)
            {
                copy[i] = ring[(start + i) % RecentFrameCount];
            }

            return copy;
        }
    }
}
