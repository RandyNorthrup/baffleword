// <copyright file="HintTier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Hints;

/// <summary>
/// How much a hint gives away. Asking again for the same word escalates one tier, up to <see cref="FullPath"/>.
/// </summary>
public enum HintTier
{
    /// <summary>
    /// No hint.
    /// </summary>
    None = 0,

    /// <summary>
    /// The tile the word starts on.
    /// </summary>
    StartTile = 1,

    /// <summary>
    /// The word's length and the path through its first two tiles.
    /// </summary>
    Opening = 2,

    /// <summary>
    /// The word's whole path, shown briefly; the word is never entered for the player.
    /// </summary>
    FullPath = 3,
}
