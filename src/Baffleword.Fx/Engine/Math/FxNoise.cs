// <copyright file="FxNoise.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Deterministic, allocation-free gradient noise for screen shake and procedural sprites.
/// </summary>
public static class FxNoise
{
    /// <summary>
    /// Smooth 1D gradient (Perlin-style) noise.
    /// </summary>
    /// <param name="x">The sample position; one unit is one lattice cell.</param>
    /// <param name="seed">Selects an independent noise channel.</param>
    /// <returns>A value in roughly [-1, 1] that is zero at lattice points.</returns>
    public static float Gradient1(float x, int seed)
    {
        int cell = (int)MathF.Floor(x);
        float f = x - cell;
        float g0 = (Hash(cell, seed) * 2f) - 1f;
        float g1 = (Hash(cell + 1, seed) * 2f) - 1f;
        float fade = f * f * f * ((f * ((f * 6f) - 15f)) + 10f);
        return Ease.Lerp(g0 * f, g1 * (f - 1f), fade) * 2f;
    }

    /// <summary>
    /// 2D value noise.
    /// </summary>
    /// <param name="x">The horizontal sample position.</param>
    /// <param name="y">The vertical sample position.</param>
    /// <param name="seed">Selects an independent noise channel.</param>
    /// <returns>A value in [0, 1].</returns>
    public static float Value2(float x, float y, int seed)
    {
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        float fx = x - ix;
        float fy = y - iy;
        float a = Hash2(ix, iy, seed);
        float b = Hash2(ix + 1, iy, seed);
        float c = Hash2(ix, iy + 1, seed);
        float d = Hash2(ix + 1, iy + 1, seed);
        float ux = fx * fx * (3f - (2f * fx));
        float uy = fy * fy * (3f - (2f * fy));
        return Ease.Lerp(Ease.Lerp(a, b, ux), Ease.Lerp(c, d, ux), uy);
    }

    /// <summary>
    /// Integer hash mapped to [0, 1].
    /// </summary>
    /// <param name="x">The lattice coordinate.</param>
    /// <param name="seed">Selects an independent channel.</param>
    /// <returns>A pseudo-random value in [0, 1].</returns>
    public static float Hash(int x, int seed)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) + ((uint)seed * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }
    }

    private static float Hash2(int x, int y, int seed) => Hash(x + (y * 57) + (seed * 131), seed);
}
