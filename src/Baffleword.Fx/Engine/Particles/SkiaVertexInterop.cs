// <copyright file="SkiaVertexInterop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Runtime.InteropServices;
using SkiaSharp;

/// <summary>
/// Allocation-free <c>DrawVertices</c>. SkiaSharp's managed overloads wrap every call in a new managed
/// <see cref="SKVertices"/> (80 bytes per call, measured), which breaks the engine's zero-allocation frame loop.
/// This calls the same three native entry points SkiaSharp itself uses, resolved from SkiaSharp's own copy of the
/// native library. It is enabled only for the native version it was validated against; any other version, or a
/// missing export, falls back to the managed overload.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S6640:Using unsafe code blocks is security-sensitive", Justification = "Calling Skia directly needs pointers. They point into arrays this class pins, with counts it checks.")]
internal static unsafe class SkiaVertexInterop
{
    /// <summary>The native Skia milestone whose C signatures this was validated against.</summary>
    public const int ValidatedNativeMajor = 119;

    private const string SkiaLibraryName = "libSkiaSharp";

    private static readonly nint _library = LoadSkia();

    private static readonly delegate* unmanaged<SKVertexMode, int, SKPoint*, SKPoint*, uint*, int, ushort*, nint> _makeCopy =
        (delegate* unmanaged<SKVertexMode, int, SKPoint*, SKPoint*, uint*, int, ushort*, nint>)Export("sk_vertices_make_copy");

    private static readonly delegate* unmanaged<nint, nint, SKBlendMode, nint, void> _drawVertices =
        (delegate* unmanaged<nint, nint, SKBlendMode, nint, void>)Export("sk_canvas_draw_vertices");

    private static readonly delegate* unmanaged<nint, void> _unref =
        (delegate* unmanaged<nint, void>)Export("sk_vertices_unref");

    /// <summary>Gets a value indicating whether the allocation-free native path is in use.</summary>
    public static bool IsNativePathAvailable => _makeCopy != null && _drawVertices != null && _unref != null;

    /// <summary>
    /// Draws a batch through the native path.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="batch">The batch; its first <see cref="VertexBatch.QuadCount"/> quads are drawn.</param>
    /// <param name="paint">The paint.</param>
    /// <returns><see langword="false"/> when the native path is unavailable and the caller must fall back.</returns>
    public static bool TryDraw(SKCanvas canvas, VertexBatch batch, SKPaint paint)
    {
        if (!IsNativePathAvailable)
        {
            return false;
        }

        int vertexCount = batch.QuadCount * 4;
        int indexCount = batch.QuadCount * 6;
        nint vertices = MakeVertices(batch, vertexCount, indexCount);
        if (vertices == nint.Zero)
        {
            return false;
        }

        _drawVertices(canvas.Handle, vertices, SKBlendMode.Modulate, paint.Handle);
        _unref(vertices);
        GC.KeepAlive(canvas);
        GC.KeepAlive(paint);
        return true;
    }

    private static nint MakeVertices(VertexBatch batch, int vertexCount, int indexCount)
    {
        // sk_vertices_make_copy copies the data, so the arrays only need pinning for the duration of the call.
        fixed (SKPoint* positions = batch.Positions)
        {
            fixed (SKPoint* texCoords = batch.TexCoords)
            {
                fixed (SKColor* colors = batch.Colors)
                {
                    fixed (ushort* indices = batch.Indices)
                    {
                        return _makeCopy(SKVertexMode.Triangles, vertexCount, positions, texCoords, (uint*)colors, indexCount, indices);
                    }
                }
            }
        }
    }

    private static nint LoadSkia()
    {
        if (SkiaSharpVersion.Native.Major != ValidatedNativeMajor)
        {
            return nint.Zero;
        }

        // Resolve exactly as SkiaSharp does, so this is the library instance SkiaSharp already loaded.
        return NativeLibrary.TryLoad(SkiaLibraryName, typeof(SKCanvas).Assembly, null, out nint handle) ? handle : nint.Zero;
    }

    private static nint Export(string name) =>
        _library != nint.Zero && NativeLibrary.TryGetExport(_library, name, out nint address) ? address : nint.Zero;
}
