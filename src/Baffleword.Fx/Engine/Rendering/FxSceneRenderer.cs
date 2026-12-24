// <copyright file="FxSceneRenderer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Owns every Skia resource (atlas, paints, shader instances, label rasters) and draws a world in a fixed order:
/// hint ghost trail, selection trail, overlays, sprite sheets, alpha particles, additive particles, labels, all inside
/// the screen-shake transform. It never changes the world, so it can draw a scratch world for warm-up. The sprite sheets
/// come from the shared sprite library, which it draws from but does not own.
/// </summary>
internal sealed class FxSceneRenderer : IDisposable
{
    private readonly ParticleAtlas _atlas;
    private readonly ParticleRenderer _particles;
    private readonly ShaderPainter _shaders;
    private readonly OverlayPainter _overlays;
    private readonly TrailPainter _trail = new();
    private readonly ScoreTextPainter _texts;
    private readonly SpriteLibrary? _sprites;
    private GRRecordingContext? _backend;
    private bool _hasBackend;

    /// <summary>
    /// Initializes a new instance of the <see cref="FxSceneRenderer"/> class.
    /// </summary>
    /// <param name="shaders">The shader effects.</param>
    /// <param name="particleCapacity">The particle pool capacity.</param>
    /// <param name="typeface">The label face.</param>
    /// <param name="sprites">The sprite sheets the world's sprites name, or <see langword="null"/> for none.</param>
    /// <param name="particleSheet">A scene's particle sheet, copied into the atlas, or <see langword="null"/> for none.</param>
    public FxSceneRenderer(FxShaderLibrary shaders, int particleCapacity, SKTypeface typeface, SpriteLibrary? sprites = null, FxParticleSheet? particleSheet = null)
    {
        _atlas = ParticleAtlas.Create(particleSheet);
        _particles = new ParticleRenderer(_atlas, particleCapacity);
        _shaders = new ShaderPainter(shaders);
        _overlays = new OverlayPainter(_shaders);
        _texts = new ScoreTextPainter(typeface);
        _sprites = sprites;
    }

    /// <summary>Gets the number of cached shader instances.</summary>
    public int CachedShaders => _shaders.CachedShaders;

    /// <summary>
    /// Draws a world.
    /// </summary>
    /// <param name="canvas">The target canvas, already in layer coordinates.</param>
    /// <param name="world">The world to draw.</param>
    /// <param name="context">The render context.</param>
    public void Draw(SKCanvas canvas, FxWorld world, FxRenderContext context)
    {
        PrepareBackend(context);
        FxRenderPolicy policy = world.Policy;
        float lead = world.Lead;
        double time = world.Time + lead;
        int save = canvas.Save();
        ShakeSample shake = world.Shake.Sample(time);
        if (!shake.IsZero)
        {
            canvas.Translate(shake.OffsetX, shake.OffsetY);
            canvas.RotateDegrees(shake.RotationDegrees, context.Width / 2f, context.Height / 2f);
        }

        _trail.Draw(canvas, world.GhostTrail, time, policy);
        _trail.Draw(canvas, world.Trail, time, policy, world.TrailColors);
        _overlays.Draw(canvas, world.Overlays.Active, time, policy);
        SpritePainter.Draw(canvas, world.Sprites.Active, _sprites, time, context.Gpu);
        _particles.Draw(canvas, world.Particles, ParticleBlend.Alpha, lead);
        _particles.Draw(canvas, world.Particles, ParticleBlend.Additive, lead);
        _texts.Draw(canvas, world.Texts.Active, time, context);
        canvas.RestoreToCount(save);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _texts.Dispose();
        _trail.Dispose();
        _overlays.Dispose();
        _shaders.Dispose();
        _particles.Dispose();
        _atlas.Dispose();
    }

    private void PrepareBackend(FxRenderContext context)
    {
        if (_hasBackend && ReferenceEquals(context.Gpu, _backend))
        {
            return;
        }

        // A new backend (first frame, GPU context recreated, or GPU lost): resources of the old one are invalid.
        _texts.Invalidate();
        _atlas.PrepareFor(context.Gpu);
        _backend = context.Gpu;
        _hasBackend = true;
    }
}
