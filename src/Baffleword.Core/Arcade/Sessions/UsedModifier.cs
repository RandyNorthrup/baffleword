// <copyright file="UsedModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A special tile a valid word used, for the screen's effect on it (Gold's burst, the Wildcard's reveal).
/// </summary>
/// <param name="TileId">The tile's id.</param>
/// <param name="Position">The square it was on when the word was found.</param>
/// <param name="ModifierId">The modifier's id.</param>
/// <param name="Letter">
/// For a <see cref="LetterRule.AnyLetter"/> tile, the letter it became in the word; <see langword="null"/> otherwise.
/// </param>
public sealed record UsedModifier(int TileId, TilePosition Position, string ModifierId, char? Letter);
