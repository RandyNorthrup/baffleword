// <copyright file="ArcadeHint.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The best word the board holds that the session hasn't found: the word, the path that spells it, and the points it
/// would score before the combo and Fever.
/// </summary>
/// <param name="Word">The word, upper case.</param>
/// <param name="Path">The squares that spell it, in order.</param>
/// <param name="Points">Its points at no combo and no Fever.</param>
public sealed record ArcadeHint(string Word, IReadOnlyList<TilePosition> Path, int Points);
