// <copyright file="FxRect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// An axis-aligned rectangle in effects-layer coordinates (device-independent pixels).
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width; zero or negative means empty.</param>
/// <param name="Height">The height; zero or negative means empty.</param>
public readonly record struct FxRect(float X, float Y, float Width, float Height)
{
    /// <summary>Gets the right edge.</summary>
    public float Right => X + Width;

    /// <summary>Gets the bottom edge.</summary>
    public float Bottom => Y + Height;

    /// <summary>Gets the center point.</summary>
    public FxPoint Center => new(X + (Width / 2f), Y + (Height / 2f));

    /// <summary>Gets a value indicating whether the rectangle has no area.</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>
    /// Creates a square of the given edge length centered on a point.
    /// </summary>
    /// <param name="center">The center point.</param>
    /// <param name="size">The edge length.</param>
    /// <returns>The centered square.</returns>
    public static FxRect CenteredAt(FxPoint center, float size) =>
        new(center.X - (size / 2f), center.Y - (size / 2f), size, size);
}
