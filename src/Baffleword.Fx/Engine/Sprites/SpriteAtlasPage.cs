// <copyright file="SpriteAtlasPage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// One page image of a trimmed sheet (<see cref="SpriteAtlas"/>).
/// </summary>
/// <param name="File">The page's file name, relative to the sheet's manifest.</param>
/// <param name="Width">The page's width in pixels.</param>
/// <param name="Height">The page's height in pixels.</param>
public sealed record SpriteAtlasPage(string File, int Width, int Height);
