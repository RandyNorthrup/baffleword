// <copyright file="GameVariants.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

/// <summary>
/// Optional twists layered on a play style. <see cref="VariantRules"/> decides which combinations a setup may use.
/// </summary>
/// <remarks>
/// The flag names are stored with high scores and statistics (<see cref="GameSetup.VariantsKey"/>), so a member must
/// never be renamed. <see cref="Numbers"/> and <see cref="Cipher"/> are the display variants: they change only what the
/// player sees on the tiles, never the board, the timer, the word rules or the scoring, and a round shows at most one of
/// them. <see cref="Seeded"/> says where the board came from.
/// </remarks>
[Flags]
public enum GameVariants
{
    /// <summary>
    /// No variants: the plain play style.
    /// </summary>
    None = 0,

    /// <summary>
    /// Every letter is shown as its place in the alphabet, A = 1 to Z = 26 (<see cref="Variants.NumbersVariant"/>).
    /// Found words are listed in letters.
    /// </summary>
    Numbers = 1 << 0,

    /// <summary>
    /// Every letter is shown as a symbol from a key drawn for the round (<see cref="Variants.CipherKey"/>), and each word
    /// found reveals its letters across the board (<see cref="Variants.CipherBoard"/>).
    /// </summary>
    Cipher = 1 << 1,

    /// <summary>
    /// The board comes from a shareable board seed (<see cref="GameSetup.BoardSeed"/>) instead of fresh entropy: a
    /// typed board code (<see cref="Random.BoardCode"/>), or a Practice replay. Seeded Tournament rounds keep a
    /// high-score table of their own.
    /// </summary>
    Seeded = 1 << 2,
}
