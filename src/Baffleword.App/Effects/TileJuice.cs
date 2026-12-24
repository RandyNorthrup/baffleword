// <copyright file="TileJuice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Immutable;

/// <summary>
/// One planned motion of one board tile: which tile, what motion, when it starts and its keyframes.
/// </summary>
/// <param name="TileIndex">The row-major tile index.</param>
/// <param name="Kind">The kind of motion.</param>
/// <param name="Delay">The delay before the motion starts (the stagger along the word).</param>
/// <param name="Duration">The motion's duration.</param>
/// <param name="Keyframes">The keyframes, starting and ending at rest.</param>
public sealed record TileJuice(
    int TileIndex,
    TileJuiceKind Kind,
    TimeSpan Delay,
    TimeSpan Duration,
    ImmutableArray<TileJuiceKeyframe> Keyframes);
