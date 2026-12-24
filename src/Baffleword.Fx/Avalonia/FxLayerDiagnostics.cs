// <copyright file="FxLayerDiagnostics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using System.Diagnostics;
using Baffleword.Fx.Engine;

/// <summary>
/// Counters written by the effects layer on both threads and readable from any thread: commands posted on the UI
/// thread, commands received and frames rendered on the render thread, the resolved backend and the last error.
/// </summary>
public sealed class FxLayerDiagnostics
{
    private const int Unknown = -1;

    private long _commandsPosted;
    private long _commandsReceived;
    private long _framesRendered;
    private long _enginesReleased;
    private long _lastRenderTicks;
    private int _messageThreadId;
    private int _renderThreadId;
    private int _hasGpu = Unknown;
    private int _quality = Unknown;
    private int _particleCount;
    private int _spriteCount;
    private int _flyingCoins;
    private int _ghostTrailPoints;
    private int _hintGlowPermille;
    private Exception? _lastError;
    private FxWarmupReport? _lastWarmup;

    /// <summary>Gets the number of commands posted to the render thread.</summary>
    public long CommandsPosted => Interlocked.Read(ref _commandsPosted);

    /// <summary>Gets the number of commands the render thread received.</summary>
    public long CommandsReceived => Interlocked.Read(ref _commandsReceived);

    /// <summary>Gets the number of frames rendered.</summary>
    public long FramesRendered => Interlocked.Read(ref _framesRendered);

    /// <summary>Gets the number of engines released on the render thread (one per detach from the visual tree).</summary>
    public long EnginesReleased => Interlocked.Read(ref _enginesReleased);

    /// <summary>Gets the managed thread that received the last command.</summary>
    public int MessageThreadId => Volatile.Read(ref _messageThreadId);

    /// <summary>Gets the managed thread that rendered the last frame.</summary>
    public int RenderThreadId => Volatile.Read(ref _renderThreadId);

    /// <summary>Gets whether the host canvas is GPU-backed, or <see langword="null"/> before the first frame.</summary>
    public bool? HasGpu => Volatile.Read(ref _hasGpu) switch
    {
        Unknown => null,
        0 => false,
        _ => true,
    };

    /// <summary>Gets the resolved quality tier, or <see langword="null"/> before the first frame.</summary>
    public FxQuality? Quality => Volatile.Read(ref _quality) is int value and not Unknown ? (FxQuality)value : null;

    /// <summary>Gets the duration of the last frame (simulation and drawing).</summary>
    public TimeSpan LastRenderDuration => TimeSpan.FromTicks(Interlocked.Read(ref _lastRenderTicks));

    /// <summary>Gets the live particle count after the last frame.</summary>
    public int ParticleCount => Volatile.Read(ref _particleCount);

    /// <summary>Gets the number of sprite sheets playing after the last frame (one-shots and coins in flight).</summary>
    public int SpriteCount => Volatile.Read(ref _spriteCount);

    /// <summary>Gets the number of coins in flight after the last frame.</summary>
    public int FlyingCoinCount => Volatile.Read(ref _flyingCoins);

    /// <summary>Gets the number of path points the hint ghost trail showed in the last frame; zero when none ran.</summary>
    public int GhostTrailPoints => Volatile.Read(ref _ghostTrailPoints);

    /// <summary>Gets the strongest hint glow drawn in the last frame, from 0 to 1.</summary>
    public float HintGlow => Volatile.Read(ref _hintGlowPermille) / 1000f;

    /// <summary>Gets the cost of the layer's recent frames: how long each took to step and draw, and what it allocated.</summary>
    public FrameSamples Frames { get; } = new();

    /// <summary>Gets the error that disabled the layer, if any; effects stop but the game keeps running.</summary>
    public Exception? LastError => Volatile.Read(ref _lastError);

    /// <summary>Gets the report of the last warm-up, if any.</summary>
    public FxWarmupReport? LastWarmup => Volatile.Read(ref _lastWarmup);

    /// <summary>Records a command posted on the UI thread.</summary>
    internal void RecordPosted() => Interlocked.Increment(ref _commandsPosted);

    /// <summary>Records a command received on the render thread.</summary>
    internal void RecordReceived()
    {
        Volatile.Write(ref _messageThreadId, Environment.CurrentManagedThreadId);
        Interlocked.Increment(ref _commandsReceived);
    }

    /// <summary>
    /// Records a rendered frame.
    /// </summary>
    /// <param name="engine">The engine that rendered it.</param>
    /// <param name="hasGpu">Whether the canvas was GPU-backed.</param>
    /// <param name="startTimestamp">The <see cref="Stopwatch"/> timestamp at which the frame started.</param>
    /// <param name="allocated">The bytes the render thread allocated while stepping and drawing it.</param>
    internal void RecordFrame(FxEngine engine, bool hasGpu, long startTimestamp, long allocated)
    {
        Volatile.Write(ref _renderThreadId, Environment.CurrentManagedThreadId);
        Volatile.Write(ref _hasGpu, hasGpu ? 1 : 0);
        Volatile.Write(ref _quality, (int)engine.Policy.Quality);
        Volatile.Write(ref _particleCount, engine.ParticleCount);
        Volatile.Write(ref _spriteCount, engine.SpriteCount);
        Volatile.Write(ref _flyingCoins, engine.FlyingCoinCount);
        Volatile.Write(ref _ghostTrailPoints, engine.GhostTrailPointCount);
        Volatile.Write(ref _hintGlowPermille, (int)MathF.Round(engine.CurrentHintGlow * 1000f));
        Volatile.Write(ref _lastWarmup, engine.LastWarmup);
        Interlocked.Exchange(ref _lastRenderTicks, Stopwatch.GetElapsedTime(startTimestamp).Ticks);
        Frames.Record(startTimestamp, allocated);
        Interlocked.Increment(ref _framesRendered);
    }

    /// <summary>Records an engine released on the render thread.</summary>
    internal void RecordEngineReleased() => Interlocked.Increment(ref _enginesReleased);

    /// <summary>
    /// Records the error that disabled the layer.
    /// </summary>
    /// <param name="error">The error.</param>
    internal void RecordError(Exception error) => Volatile.Write(ref _lastError, error);
}
