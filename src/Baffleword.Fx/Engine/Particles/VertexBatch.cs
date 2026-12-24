// <copyright file="VertexBatch.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Pre-sized vertex arrays for one batched <c>DrawVertices</c> call: textured, per-vertex colored quads. The
/// arrays are allocated once for the pool capacity, so building and flushing a batch never allocates.
/// </summary>
internal sealed class VertexBatch
{
    private readonly SKPoint[] _positions;
    private readonly SKPoint[] _texCoords;
    private readonly SKColor[] _colors;
    private readonly ushort[] _indices;
    private int _fallbackFilledQuads;

    /// <summary>
    /// Initializes a new instance of the <see cref="VertexBatch"/> class.
    /// </summary>
    /// <param name="maxQuads">The largest number of quads per batch.</param>
    public VertexBatch(int maxQuads)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxQuads);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxQuads, ParticlePool.MaxCapacity);
        _positions = new SKPoint[maxQuads * 4];
        _texCoords = new SKPoint[maxQuads * 4];
        _colors = new SKColor[maxQuads * 4];
        _indices = new ushort[maxQuads * 6];
        for (int quad = 0; quad < maxQuads; quad++)
        {
            int v = quad * 4;
            int i = quad * 6;
            _indices[i] = (ushort)v;
            _indices[i + 1] = (ushort)(v + 1);
            _indices[i + 2] = (ushort)(v + 2);
            _indices[i + 3] = (ushort)v;
            _indices[i + 4] = (ushort)(v + 2);
            _indices[i + 5] = (ushort)(v + 3);
        }
    }

    /// <summary>Gets the number of quads added since <see cref="Begin"/>.</summary>
    public int QuadCount { get; private set; }

    /// <summary>Gets the vertex positions.</summary>
    internal SKPoint[] Positions => _positions;

    /// <summary>Gets the texture coordinates.</summary>
    internal SKPoint[] TexCoords => _texCoords;

    /// <summary>Gets the vertex colors.</summary>
    internal SKColor[] Colors => _colors;

    /// <summary>Gets the triangle indices.</summary>
    internal ushort[] Indices => _indices;

    /// <summary>
    /// Starts a new batch.
    /// </summary>
    public void Begin() => QuadCount = 0;

    /// <summary>
    /// Adds a quad. Quads beyond the capacity are dropped.
    /// </summary>
    /// <param name="quad">The quad geometry.</param>
    /// <param name="source">The atlas texels to map onto the quad.</param>
    /// <param name="color">The tint, which modulates the sprite.</param>
    public void Add(in QuadGeometry quad, SKRect source, SKColor color)
    {
        int v = QuadCount * 4;
        if (v >= _positions.Length)
        {
            return;
        }

        float ax = quad.HalfWidth * quad.Cos;
        float ay = quad.HalfWidth * quad.Sin;
        float bx = -quad.HalfHeight * quad.Sin;
        float by = quad.HalfHeight * quad.Cos;
        float cx = quad.CenterX;
        float cy = quad.CenterY;
        _positions[v] = new SKPoint(cx - ax - bx, cy - ay - by);
        _positions[v + 1] = new SKPoint(cx + ax - bx, cy + ay - by);
        _positions[v + 2] = new SKPoint(cx + ax + bx, cy + ay + by);
        _positions[v + 3] = new SKPoint(cx - ax + bx, cy - ay + by);
        _texCoords[v] = new SKPoint(source.Left, source.Top);
        _texCoords[v + 1] = new SKPoint(source.Right, source.Top);
        _texCoords[v + 2] = new SKPoint(source.Right, source.Bottom);
        _texCoords[v + 3] = new SKPoint(source.Left, source.Bottom);
        _colors[v] = color;
        _colors[v + 1] = color;
        _colors[v + 2] = color;
        _colors[v + 3] = color;
        QuadCount++;
    }

    /// <summary>
    /// Draws the batch in one call. Vertex colors modulate the paint's shader (the atlas).
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="paint">The paint carrying the atlas shader and blend mode.</param>
    public void Flush(SKCanvas canvas, SKPaint paint)
    {
        if (QuadCount == 0 || SkiaVertexInterop.TryDraw(canvas, this, paint))
        {
            return;
        }

        // Managed fallback: SkiaSharp's overload takes whole arrays, so unused quads are collapsed to zero area.
        if (_fallbackFilledQuads > QuadCount)
        {
            Array.Clear(_positions, QuadCount * 4, (_fallbackFilledQuads - QuadCount) * 4);
        }

        _fallbackFilledQuads = QuadCount;
        canvas.DrawVertices(SKVertexMode.Triangles, _positions, _texCoords, _colors, SKBlendMode.Modulate, _indices, paint);
    }
}
