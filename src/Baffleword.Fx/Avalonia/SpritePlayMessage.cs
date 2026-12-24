// <copyright file="SpritePlayMessage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;

/// <summary>
/// What a sprite-sheet player's render-thread handler plays next: a sheet's clip from its start, or nothing.
/// </summary>
/// <param name="Sheet">The sheet, or <see langword="null"/> to draw nothing.</param>
/// <param name="Timeline">The clip's timeline on the sheet.</param>
internal sealed record SpritePlayMessage(SpriteSheet? Sheet, SpriteTimeline? Timeline);
