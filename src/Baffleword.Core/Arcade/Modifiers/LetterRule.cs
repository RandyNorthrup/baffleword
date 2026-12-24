// <copyright file="LetterRule.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How a tile's letters count when a word is traced through it.
/// </summary>
public enum LetterRule
{
    /// <summary>The tile counts as the face its die shows, such as "A" or "QU".</summary>
    Face,

    /// <summary>
    /// The tile counts as any one letter: the word resolver picks the letter that makes the best valid word, and the
    /// board shows which letter it became (the Wildcard).
    /// </summary>
    AnyLetter,
}
