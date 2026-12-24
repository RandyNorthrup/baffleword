// <copyright file="LetterRarity.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Collections.Frozen;
using Baffleword.Core.Models;

/// <summary>
/// Letter rarity: how rare each letter is on the board's own dice, so the rarity bonus
/// (<see cref="ArcadeScoring.RarityBonusOf(char)"/>) is the game's own and rare letters such as Q, Z, X and J are
/// worth chasing.
/// </summary>
/// <remarks>
/// A letter's count is how many faces of the board's dice show it (both letters of a two-letter face count; blocked
/// faces don't). Its tier is log2(most common letter's count ÷ its count), rounded half away from zero and kept from 0
/// to <see cref="MaximumTier"/>; a letter on no face is the rarest tier. On the Standard dice E and T are tier 0,
/// A, N and S tier 1, B, C and M tier 2, and J, K, Q, X and Z tier 3, so with the shipped 10 points per tier² they
/// earn 0, 10, 40 and 90.
/// </remarks>
public sealed class LetterRarity
{
    /// <summary>The rarest tier.</summary>
    public const int MaximumTier = 4;

    private const int Letters = 26;

    private static readonly FrozenDictionary<GameMode, LetterRarity> _byBoard = Enum.GetValues<GameMode>()
        .ToFrozenDictionary(mode => mode, mode => new LetterRarity(GameModeConfig.ForMode(mode).Dice));

    private readonly int[] _counts = new int[Letters];
    private readonly int[] _tiers = new int[Letters];

    /// <summary>
    /// Initializes a new instance of the <see cref="LetterRarity"/> class from a set of dice.
    /// </summary>
    /// <param name="dice">The dice whose faces are counted.</param>
    public LetterRarity(IEnumerable<Die> dice)
    {
        ArgumentNullException.ThrowIfNull(dice);
        foreach (char letter in dice.SelectMany(die => die.Faces).SelectMany(face => face).Where(char.IsAsciiLetterUpper))
        {
            _counts[letter - 'A']++;
        }

        int most = _counts.Max();
        for (int i = 0; i < Letters; i++)
        {
            _tiers[i] = _counts[i] == 0 || most == 0
                ? MaximumTier
                : Math.Clamp((int)Math.Round(Math.Log2(most / (double)_counts[i]), MidpointRounding.AwayFromZero), 0, MaximumTier);
        }
    }

    /// <summary>
    /// Gets the rarity of a board's dice.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The rarity, computed once per board.</returns>
    public static LetterRarity For(GameMode board) => _byBoard[board];

    /// <summary>
    /// Gets how many faces of the dice show a letter.
    /// </summary>
    /// <param name="letter">The letter, in either case.</param>
    /// <returns>The count; 0 for a character that is not a letter.</returns>
    public int CountOf(char letter) => IndexOf(letter) is int index and >= 0 ? _counts[index] : 0;

    /// <summary>
    /// Gets a letter's rarity tier.
    /// </summary>
    /// <param name="letter">The letter, in either case.</param>
    /// <returns>0 (common) to <see cref="MaximumTier"/>; 0 for a character that is not a letter.</returns>
    public int TierOf(char letter) => IndexOf(letter) is int index and >= 0 ? _tiers[index] : 0;

    private static int IndexOf(char letter)
    {
        char upper = char.ToUpperInvariant(letter);
        return char.IsAsciiLetterUpper(upper) ? upper - 'A' : -1;
    }
}
