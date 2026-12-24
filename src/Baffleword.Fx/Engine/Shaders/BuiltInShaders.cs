// <copyright file="BuiltInShaders.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The built-in SkSL effects. Both evaluate a rounded-rectangle signed distance analytically, so they cost one pass
/// over the tile area and need no offscreen blur.
/// </summary>
public static class BuiltInShaders
{
    /// <summary>Shared SkSL helpers: a hash and a rounded-rectangle signed distance.</summary>
    public const string Prelude = """
        float hash21(float2 p) {
            p = fract(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }
        float sdRoundRect(float2 p, float2 halfSize, float r) {
            float2 q = abs(p) - halfSize + float2(r);
            return length(max(q, float2(0.0))) + min(max(q.x, q.y), 0.0) - r;
        }

        """;

    /// <summary>The glow program: Gaussian falloff outside the shape plus a soft inner rim.</summary>
    public const string GlowSource = Prelude + """
        uniform float2 size;
        uniform float radius;
        uniform float spread;
        uniform half4 color;
        half4 main(float2 xy) {
            float2 halfSize = size * 0.5;
            float d = sdRoundRect(xy - halfSize, halfSize, radius);
            float s = max(spread, 0.5);
            float outer = exp(-(max(d, 0.0) * max(d, 0.0)) / (s * s)) * 0.85;
            float inner = (1.0 - smoothstep(0.0, s * 0.5, -d)) * 0.6;
            float a = d > 0.0 ? outer : inner;
            return color * half(a);
        }
        """;

    /// <summary>The shimmer program: a diagonal band with a trailing echo and glitter, clipped to the shape.</summary>
    public const string ShimmerSource = Prelude + """
        uniform float2 size;
        uniform float radius;
        uniform float progress;
        uniform half4 color;
        half4 main(float2 xy) {
            float2 halfSize = size * 0.5;
            float d = sdRoundRect(xy - halfSize, halfSize, radius);
            float inside = clamp(0.5 - d, 0.0, 1.0);
            if (inside <= 0.0) {
                return half4(0.0);
            }
            float2 uv = xy / max(size, float2(1.0));
            float s = uv.x * 0.8 + uv.y * 0.5;
            float x = s - (progress * 1.9 - 0.3);
            float band = exp(-x * x / 0.006) + 0.5 * exp(-(x + 0.14) * (x + 0.14) / 0.0012);
            float glitter = step(0.93, hash21(floor(uv * 9.0) + floor(progress * 12.0))) * band * 0.8;
            float rim = smoothstep(-3.0, 0.0, d) * 0.3 * sin(3.14159 * progress);
            float a = clamp((band * 0.8 + glitter + rim) * inside, 0.0, 1.0);
            return color * half(a);
        }
        """;

    /// <summary>
    /// Compiles the glow effect.
    /// </summary>
    /// <returns>The effect.</returns>
    public static SkslShaderEffect CreateGlow() => new(FxShaderNames.Glow, GlowSource, static (uniforms, _, p) =>
    {
        uniforms["size"] = new[] { p.Width, p.Height };
        uniforms["radius"] = p.CornerRadius;
        uniforms["spread"] = p.Spread;
        uniforms["color"] = p.PremultipliedColor();
    });

    /// <summary>
    /// Compiles the shimmer effect.
    /// </summary>
    /// <returns>The effect.</returns>
    public static SkslShaderEffect CreateShimmer() => new(FxShaderNames.Shimmer, ShimmerSource, static (uniforms, _, p) =>
    {
        uniforms["size"] = new[] { p.Width, p.Height };
        uniforms["radius"] = p.CornerRadius;
        uniforms["progress"] = p.Progress;
        uniforms["color"] = p.PremultipliedColor();
    });
}
