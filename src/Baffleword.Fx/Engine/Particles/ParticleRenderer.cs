// <copyright file="ParticleRenderer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws a particle pool from the atlas with one batched <c>DrawVertices</c> call per blend group, evaluating the
/// life curves (size, color, stretch, tumble) per particle. Allocation-free after construction.
/// </summary>
internal sealed class ParticleRenderer : IDisposable
{
    private const float ConfettiMinWidth = 0.12f;
    private const float ConfettiBackShade = 0.62f;

    private static readonly SKSamplingOptions _sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    private readonly ParticleAtlas _atlas;
    private readonly VertexBatch _batch;
    private readonly SKPaint _alphaPaint = new() { IsAntialias = false, BlendMode = SKBlendMode.SrcOver };
    private readonly SKPaint _additivePaint = new() { IsAntialias = false, BlendMode = SKBlendMode.Plus };
    private SKShader? _shader;
    private SKImage? _shaderImage;

    /// <summary>
    /// Initializes a new instance of the <see cref="ParticleRenderer"/> class.
    /// </summary>
    /// <param name="atlas">The sprite atlas.</param>
    /// <param name="capacity">The largest number of particles per draw.</param>
    public ParticleRenderer(ParticleAtlas atlas, int capacity)
    {
        _atlas = atlas;
        _batch = new VertexBatch(capacity);
    }

    /// <summary>
    /// Draws the live particles of one blend group.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="pool">The particles.</param>
    /// <param name="blend">The blend group to draw.</param>
    /// <param name="lead">Seconds to extrapolate past the last simulated step (render interpolation).</param>
    public void Draw(SKCanvas canvas, ParticlePool pool, ParticleBlend blend, float lead)
    {
        if (pool.Count == 0)
        {
            return;
        }

        EnsureShader();
        _batch.Begin();
        Span<Particle> alive = pool.Alive;
        for (int i = 0; i < alive.Length; i++)
        {
            ref readonly Particle p = ref alive[i];
            if (p.Blend != blend || p.Age + lead < 0f)
            {
                continue;
            }

            SpriteRegion region = p.SheetFrame > 0 && _atlas.SheetFrameCount > 0 ? _atlas.Sheet(SheetFrameOf(in p, lead)) : _atlas[p.Sprite];
            QuadGeometry quad = Resolve(in p, lead, region, out SKColor color);
            if (color.Alpha > 0)
            {
                _batch.Add(in quad, region.Source, color);
            }
        }

        SKPaint paint = blend == ParticleBlend.Additive ? _additivePaint : _alphaPaint;
        paint.Shader = _shader;
        _batch.Flush(canvas, paint);
        paint.Shader = null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _shader?.Dispose();
        _alphaPaint.Dispose();
        _additivePaint.Dispose();
    }

    /// <summary>
    /// Gets the sheet frame a particle shows now: its frame, or, for a two-frame sprite, the frame its alternation is
    /// on (the first frame during even beats, the second during odd ones).
    /// </summary>
    /// <param name="p">The particle.</param>
    /// <param name="lead">Seconds past the last simulated step.</param>
    /// <returns>The frame, counted from 0.</returns>
    internal static int SheetFrameOf(in Particle p, float lead)
    {
        if (p.SheetAlternate <= 0 || p.AlternateRate <= 0f)
        {
            return p.SheetFrame - 1;
        }

        float age = Math.Max(0f, p.Age + lead);
        return ((int)(age * p.AlternateRate) & 1) == 0 ? p.SheetFrame - 1 : p.SheetAlternate - 1;
    }

    private static QuadGeometry Resolve(in Particle p, float lead, SpriteRegion region, out SKColor color)
    {
        float age = Math.Max(0f, p.Age + lead);
        float t = Ease.Clamp01(age / p.Life);
        float size = Ease.Lerp(p.StartSize, p.EndSize, Ease.Apply(p.SizeEase, t));
        float halfHeight = size * 0.5f;
        float halfWidth = halfHeight * region.Aspect;
        float angle = p.Rotation + (p.RotationSpeed * lead);
        float x = p.X + (p.VelocityX * lead);
        float y = p.Y + (p.VelocityY * lead);
        color = p.Ramp.At(t);
        switch (p.Shape)
        {
            case ParticleShape.Streak:
                float speed = MathF.Sqrt((p.VelocityX * p.VelocityX) + (p.VelocityY * p.VelocityY));
                halfWidth *= 1f + (speed * p.Stretch);
                angle = MathF.Atan2(p.VelocityY, p.VelocityX);
                break;
            case ParticleShape.Confetti:
                float facing = MathF.Cos(p.Flip + (p.FlipSpeed * lead));
                halfWidth *= MathF.Max(ConfettiMinWidth, MathF.Abs(facing));
                color = facing < 0f ? FxColors.Scale(color, ConfettiBackShade) : color;
                break;
            default:
                break;
        }

        return new QuadGeometry(x, y, halfWidth, halfHeight, MathF.Cos(angle), MathF.Sin(angle));
    }

    private void EnsureShader()
    {
        SKImage image = _atlas.Image;
        if (ReferenceEquals(image, _shaderImage))
        {
            return;
        }

        _shader?.Dispose();
        _shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, _sampling);
        _shaderImage = image;
    }
}
