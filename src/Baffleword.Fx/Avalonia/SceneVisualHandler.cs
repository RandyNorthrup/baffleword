// <copyright file="SceneVisualHandler.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using System.Diagnostics;
using Baffleword.Fx.Engine;
using Baffleword.Fx.Scenes;
using global::Avalonia;
using global::Avalonia.Media;
using global::Avalonia.Rendering.Composition;
using global::Avalonia.Skia;
using SkiaSharp;

/// <summary>
/// Draws a living scene inside Avalonia's compositor. Every member runs on the render thread: scenes and preferences
/// arrive as messages, the handler ticks itself only while the scene moves (drift or ambient particles) and costs
/// nothing while it is still, and it holds a texture lease for the scene it draws, letting go of it when the scene
/// changes or the control leaves the screen. While only the ambient particles move, each tick redraws just where the
/// particles were and where they are now, not the whole window, so a still screen with a few dust motes stays cheap
/// even on a software renderer.
/// </summary>
internal sealed class SceneVisualHandler : CompositionCustomVisualHandler
{
    /// <summary>The message that tells the handler to let go of everything (the scene left the visual tree).</summary>
    internal static readonly object ShutdownMessage = new();

    private const int AmbientCapacity = 1024;
    private const float SizeTolerance = 0.01f;

    // Past this many particles a partial redraw saves nothing: the whole scene is redrawn.
    private const int MaxPartialRedraws = 48;

    // Anti-aliasing reaches a little past a particle's box.
    private const double RedrawMargin = 2;

    private readonly SceneDiagnostics _diagnostics;
    private readonly bool _shadersOnRaster;
    private readonly FxRect[] _drawn = new FxRect[MaxPartialRedraws];
    private readonly FxRect[] _moved = new FxRect[MaxPartialRedraws];
    private SceneRenderer? _renderer;
    private FxEngine? _ambient;
    private FxParticleSheet? _ambientSheet;
    private SceneTextureLease? _lease;
    private FxRenderContext? _context;
    private FxQualityMode _quality;
    private bool _reducedMotion;
    private SceneAsset? _ambientAsset;
    private FxRect _ambientArea;
    private TimeSpan? _start;
    private TimeSpan? _lastTick;
    private bool _ticking;
    private bool _moving;
    private bool _drifting;
    private bool _faulted;
    private bool _redrawAll = true;
    private int _drawnCount = -1;

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneVisualHandler"/> class.
    /// </summary>
    /// <param name="diagnostics">The diagnostics to write.</param>
    /// <param name="shadersOnRaster">Whether the drift shader may run on a CPU canvas.</param>
    public SceneVisualHandler(SceneDiagnostics diagnostics, bool shadersOnRaster)
    {
        _diagnostics = diagnostics;
        _shadersOnRaster = shadersOnRaster;
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in the decorative scene must never take down the compositor or the game; the scene stops drawing and reports the error.")]
    public override void OnMessage(object message)
    {
        if (ReferenceEquals(message, ShutdownMessage))
        {
            Shutdown();
            return;
        }

        try
        {
            switch (message)
            {
                case SceneMessage scene:
                    Swap(scene.Lease);
                    break;
                case ScenePolicyMessage policy:
                    _quality = policy.Quality;
                    _reducedMotion = policy.ReducedMotion;
                    _ambient?.Apply(new SetQualityCommand(_quality));
                    _ambient?.Apply(new SetReducedMotionCommand(_reducedMotion));
                    break;
                default:
                    return;
            }
        }
        catch (Exception ex)
        {
            Fault(ex);
            return;
        }

        _redrawAll = true;
        Invalidate();
        StartTicking();
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in the decorative scene must never take down the compositor or the game; the scene stops drawing and reports the error.")]
    public override void OnAnimationFrameUpdate()
    {
        if (_faulted || _lease is null)
        {
            _ticking = false;
            return;
        }

        try
        {
            // The particles move here, before the frame is drawn, so the redraw can cover exactly where they go.
            if (_ambient is { } ambient)
            {
                TimeSpan now = CompositionNow;
                double delta = _lastTick is TimeSpan last ? (now - last).TotalSeconds : 0;
                _lastTick = now;
                ambient.Advance(delta);
            }

            InvalidateChanges();
        }
        catch (Exception ex)
        {
            Fault(ex);
            return;
        }

        if (!_moving)
        {
            // One last frame shows the still scene; then nothing runs until a message arrives.
            _ticking = false;
            _lastTick = null;
            return;
        }

        RegisterForNextAnimationFrameUpdate();
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A fault in the decorative scene must never take down the compositor or the game; the scene stops drawing and reports the error.")]
    public override void OnRender(ImmediateDrawingContext drawingContext)
    {
        if (_faulted || _lease is null)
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
            RenderFrame(leaseFeature, _lease);
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    /// <summary>
    /// Starts a scene's ambient on its engine, once the engine knows its backend: a new engine learns it only when it
    /// first draws, and on Auto it would prewarm the scene at Low on a GPU canvas, then draw it at High with a thin
    /// field that fills in over the next ten seconds.
    /// </summary>
    /// <param name="engine">The scene's ambient engine.</param>
    /// <param name="command">The scene's ambient.</param>
    /// <param name="hasGpu">Whether the canvas the scene draws on is GPU-backed.</param>
    internal static void StartAmbient(FxEngine engine, SetAmbientCommand command, bool hasGpu)
    {
        ArgumentNullException.ThrowIfNull(engine);
        engine.SetBackend(hasGpu);
        engine.Apply(command);
    }

    private static float PixelScaleOf(SKCanvas canvas)
    {
        SKMatrix matrix = canvas.TotalMatrix;
        float scale = MathF.Sqrt((matrix.ScaleX * matrix.ScaleX) + (matrix.SkewY * matrix.SkewY));
        return scale > 0f ? scale : 1f;
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) < SizeTolerance;

    private static Rect Grown(FxRect box) =>
        new Rect(box.X, box.Y, Math.Max(0, box.Width), Math.Max(0, box.Height)).Inflate(RedrawMargin);

    private void InvalidateChanges()
    {
        // A new scene, new preferences, the drift or an unknown set of particles: the whole scene changes.
        if (_redrawAll || _drifting || _ambient is null || _drawnCount < 0
            || !_ambient.TryCopyParticleBounds(_moved, out int moved))
        {
            _redrawAll = false;
            Invalidate();
            return;
        }

        // Only the particles move: redraw where each one was drawn and where it is now.
        for (int i = 0; i < _drawnCount; i++)
        {
            Invalidate(Grown(_drawn[i]));
        }

        for (int i = 0; i < moved; i++)
        {
            Invalidate(Grown(_moved[i]));
        }
    }

    private void RenderFrame(ISkiaSharpApiLeaseFeature leaseFeature, SceneTextureLease scene)
    {
        long start = Stopwatch.GetTimestamp();
        using ISkiaSharpApiLease lease = leaseFeature.Lease();

        // The scene's own allocations, after the compositor's canvas lease: a still frame allocates nothing.
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        SKCanvas canvas = lease.SkCanvas;
        Vector size = EffectiveSize;
        FxRenderContext context = ContextFor(lease.GrContext, (float)size.X, (float)size.Y, PixelScaleOf(canvas));
        SceneAsset asset = scene.Asset;
        SceneTextures textures = scene.Textures;
        ScenePolicy policy = ScenePolicy.Resolve(_quality, _reducedMotion, context.HasGpu, _shadersOnRaster, textures.Depth is not null);
        TimeSpan now = CompositionNow;
        _start ??= now;
        FxPoint drift = policy.Drifts
            ? SceneDrift.Offset((now - _start.Value).TotalSeconds, SceneRenderer.Amplitude(asset.Layout, context.Width))
            : default;

        SceneRenderer renderer = _renderer ??= new SceneRenderer();
        int save = canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, context.Width, context.Height));
        renderer.Draw(canvas, textures, asset.Layout, asset.Tint, context, drift, policy.Drifts);

        FxEngine ambient = EnsureAmbient(asset, textures, new FxRect(0f, 0f, context.Width, context.Height), context.HasGpu);
        _drawnCount = 0;
        if (policy.ShowsParticles)
        {
            ambient.Render(canvas, context);
            _drawnCount = ambient.TryCopyParticleBounds(_drawn, out int drawn) ? drawn : -1;
        }

        canvas.RestoreToCount(save);
        _drifting = policy.Drifts;
        _moving = policy.Drifts || (policy.ShowsParticles && !ambient.IsIdle);
        _diagnostics.RecordFrame(
            start,
            GC.GetAllocatedBytesForCurrentThread() - allocated,
            new SceneFrameRecord(true, policy.Drifts, drift, ambient.ParticleCount, policy.Quality, renderer.CompositesBuilt));
        if (_moving)
        {
            StartTicking();
        }
    }

    // The scene's ambient engine: a look's own layers need an engine whose atlas holds that look's particle sheet, so a
    // scene with another sheet gets a new engine; a preset (or none) draws from the procedural sprites alone.
    private FxEngine EnsureAmbient(SceneAsset asset, SceneTextures textures, FxRect area, bool hasGpu)
    {
        FxParticleSheet? sheet = asset.AmbientLayers.IsDefaultOrEmpty ? null : textures.ParticleSheet;
        if (_ambient is not null && !ReferenceEquals(sheet, _ambientSheet))
        {
            _ambient.Dispose();
            _ambient = null;
            _ambientAsset = null;
        }

        FxEngine engine = _ambient ??= new FxEngine(new FxEngineOptions
        {
            Presets = AmbientPresets.CreateLibrary(),
            ParticleCapacity = AmbientCapacity,
            WarmupOnFirstFrame = false,
            Quality = _quality,
            ReducedMotion = _reducedMotion,
            ParticleSheet = sheet,
        });
        _ambientSheet = sheet;

        if (!ReferenceEquals(asset, _ambientAsset) || !Near(area.Width, _ambientArea.Width) || !Near(area.Height, _ambientArea.Height))
        {
            _ambientAsset = asset;
            _ambientArea = area;
            StartAmbient(engine, new SetAmbientCommand(asset.AmbientPresetId, area) { Layers = sheet is null ? [] : asset.AmbientLayers }, hasGpu);
            _redrawAll = true;
        }

        return engine;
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

    private void Swap(SceneTextureLease? lease)
    {
        bool sameScene = lease is not null && ReferenceEquals(_lease?.Asset, lease.Asset);
        _diagnostics.RecordScene(lease?.Textures.Scene.Width ?? 0);
        if (_lease is not null)
        {
            _lease.Dispose();
            _diagnostics.RecordLeaseReleased();
        }

        _lease = lease;
        if (!sameScene)
        {
            _ambientAsset = null;
            _start = null;
            _lastTick = null;
        }

        _moving = lease is not null;
        _drawnCount = -1;
    }

    private void StartTicking()
    {
        if (_ticking || _faulted || _lease is null)
        {
            return;
        }

        _ticking = true;
        RegisterForNextAnimationFrameUpdate();
    }

    private void Fault(Exception error)
    {
        _faulted = true;
        _ticking = false;
        _diagnostics.RecordError(error);
        Shutdown();
    }

    private void Shutdown()
    {
        if (_lease is not null)
        {
            _lease.Dispose();
            _diagnostics.RecordLeaseReleased();
            _lease = null;
        }

        _renderer?.Dispose();
        _renderer = null;
        _ambient?.Dispose();
        _ambient = null;
        _ambientSheet = null;
        _ambientAsset = null;
        _context = null;
        _ticking = false;
        _drawnCount = -1;
    }
}
