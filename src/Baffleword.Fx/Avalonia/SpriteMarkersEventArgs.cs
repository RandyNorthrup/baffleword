// <copyright file="SpriteMarkersEventArgs.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;

/// <summary>
/// The marker frames a <see cref="SpriteSheetPlayer"/>'s clip just crossed.
/// </summary>
/// <param name="markers">The markers.</param>
public sealed class SpriteMarkersEventArgs(SpriteMarkers markers) : EventArgs
{
    /// <summary>Gets the markers crossed.</summary>
    public SpriteMarkers Markers { get; } = markers;
}
