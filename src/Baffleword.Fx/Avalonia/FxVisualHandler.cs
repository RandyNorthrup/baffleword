// <copyright file="FxVisualHandler.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using System.Diagnostics;
using Baffleword.Fx.Engine;
using global::Avalonia;
using global::Avalonia.Media;
using global::Avalonia.Rendering.Composition;
using global::Avalonia.Skia;
using SkiaSharp;

/// <summary>
/// Runs the engine inside Avalonia's compositor. Every member runs on the render thread: commands arrive through
/// <see cref="OnMessage"/>, the handler keeps itself ticking with animation-frame callbacks only while effects run
/// (zero cost when idle) and draws into the leased Skia canvas. The UI thread never touches the engine. The effects
/// advance by the compositor's frame clock, or by the host's clock when it provides one.
/// </summary>
internal sealed class FxVisualHandler : CompositionCustomVisualHandler
{
    /// <summary>The message that tells the handler to release its engine (the layer left the visual tree).</summary>
    internal static readonly object ShutdownMessage = new();

    private const float SizeTolerance = 0.01f;

    private readonly FxEngineOptions _options;
    private readonly FxLayerDiagnostics _diagnostics;
    private FxEngine? _engine;
    private FxRenderContext? _context;
    private TimeProvider? _clock;
    private TimeSpan? _lastTick;
    private bool _isTicking;
    private bool _isFaulted;

    /// <summary>
    /// Initializes a new instance of the <see cref="FxVisualHandler"/> class.
    /// </summary>
    /// <param name="options">The engine options.</param>
    /// <param name="diagnostics">The diagnostics to write.</param>
    /// <param name="clock">The clock the effects advance by, or <see langword="null"/> for the compositor's.</param>
    public FxVisualHandler(FxEngineOptions options, FxLayerDiagnostics diagnostics, TimeProvider? clock)
    {
        _options = options;
        _diagnostics = diagnostics;
        _clock = clock;
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in optional visual effects must never take down the compositor or the game; the layer disables itself and reports the error.")]
    public override void OnMessage(object message)
    {
        if (ReferenceEquals(message, ShutdownMessage))
        {
            Shutdown();
            return;
        }

        if (message is FxClockMessage clock)
        {
            // The next frame starts the new clock's count, so the change never reads as a jump in time.
            _clock = clock.Clock;
            _lastTick = null;
            return;
        }

        if (message is not FxCommand command || _isFaulted)
        {
            return;
        }

        _diagnostics.RecordReceived();
        try
        {
            EnsureEngine().Apply(command);
        }
        catch (Exception ex)
        {
            Fault(ex);
            return;
        }

        StartTicking();
    }

    /// <inheritdoc/>
    public override void OnAnimationFrameUpdate()
    {
        if (_engine is null || _isFaulted)
        {
            _isTicking = false;
            return;
        }

        Invalidate();
        if (_engine.IsIdle)
        {
            // Draw one last (empty) frame, then stop ticking until the next command.
            _isTicking = false;
            _lastTick = null;
            return;
        }

        RegisterForNextAnimationFrameUpdate();
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in optional visual effects must never take down the compositor or the game; the layer disables itself and reports the error.")]
    public override void OnRender(ImmediateDrawingContext drawingContext)
    {
        if (_isFaulted || _engine is null)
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
            RenderFrame(leaseFeature);
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    private static float PixelScaleOf(SKCanvas canvas)
    {
        SKMatrix matrix = canvas.TotalMatrix;
        float scale = MathF.Sqrt((matrix.ScaleX * matrix.ScaleX) + (matrix.SkewY * matrix.SkewY));
        return scale > 0f ? scale : 1f;
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) < SizeTolerance;

    private void RenderFrame(ISkiaSharpApiLeaseFeature leaseFeature)
    {
        long start = Stopwatch.GetTimestamp();
        FxEngine engine = EnsureEngine();
        TimeSpan now = _clock?.GetElapsedTime(0) ?? CompositionNow;
        double delta = _lastTick is TimeSpan last ? (now - last).TotalSeconds : 0;
        _lastTick = now;

        // What the engine allocates stepping and drawing is measured; the host's canvas lease, as the scene's, is not.
        long stepping = GC.GetAllocatedBytesForCurrentThread();
        engine.Advance(delta);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - stepping;

        using ISkiaSharpApiLease lease = leaseFeature.Lease();
        long drawing = GC.GetAllocatedBytesForCurrentThread();
        SKCanvas canvas = lease.SkCanvas;
        Vector size = EffectiveSize;
        FxRenderContext context = ContextFor(lease.GrContext, (float)size.X, (float)size.Y, PixelScaleOf(canvas));
        int save = canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, context.Width, context.Height));
        engine.Render(canvas, context);
        canvas.RestoreToCount(save);
        _diagnostics.RecordFrame(engine, context.HasGpu, start, allocated + GC.GetAllocatedBytesForCurrentThread() - drawing);
        if (!engine.IsIdle)
        {
            StartTicking();
        }
    }

    private FxRenderContext ContextFor(GRRecordingContext? gpu, float width, float height, float pixelScale)
    {
        FxRenderContext? current = _context;
        if (current is null || !ReferenceEquals(current.Gpu, gpu) || !Near(current.Width, width)
            || !Near(current.Height, height) || !Near(current.PixelScale, pixelScale))
        {
            current = new FxRenderContext(gpu, width, height, pixelScale);
            _context = current;
        }

        return current;
    }

    private FxEngine EnsureEngine() => _engine ??= new FxEngine(_options);

    private void StartTicking()
    {
        if (_isTicking || _isFaulted)
        {
            return;
        }

        _isTicking = true;
        _lastTick = null;
        RegisterForNextAnimationFrameUpdate();
        Invalidate();
    }

    private void Fault(Exception error)
    {
        _isFaulted = true;
        _isTicking = false;
        _diagnostics.RecordError(error);
        Shutdown();
    }

    private void Shutdown()
    {
        if (_engine is not null)
        {
            _engine.Dispose();
            _diagnostics.RecordEngineReleased();
        }

        _engine = null;
        _context = null;
        _lastTick = null;
    }
}
