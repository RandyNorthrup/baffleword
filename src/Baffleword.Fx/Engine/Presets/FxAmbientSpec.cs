// <copyright file="FxAmbientSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A scene's ambient life as data: one particle layer emitted steadily over a region of the scene, such as dust in a
/// sunbeam or steam over a café counter. Sizes and speeds in <see cref="Particles"/> are in units of the region's
/// shorter edge, so the ambience looks the same at every window size.
/// </summary>
public sealed record FxAmbientSpec
{
    /// <summary>Gets the particle layer; its spawn shape is normally <see cref="FxSpawnShape.Area"/>.</summary>
    public required FxEmitterSpec Particles { get; init; }

    /// <summary>
    /// Gets the particles emitted per second for every million square device-independent pixels of the region, before
    /// the quality tier thins them.
    /// </summary>
    public float RatePerMegapixel { get; init; } = 6f;

    /// <summary>Gets the region particles start in, as fractions of the scene (x, y, width, height).</summary>
    public FxRect Region { get; init; } = new(0f, 0f, 1f, 1f);

    /// <summary>
    /// Gets the seconds simulated when the ambience starts, so a scene opens already alive instead of filling up.
    /// </summary>
    public float PrewarmSeconds { get; init; } = 6f;
}
