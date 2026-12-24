// <copyright file="ArcadeScoring.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <summary>
/// Arcade scoring. A word's points are its base points (the official Tournament length table,
/// times <see cref="ArcadeTuning.PointsPerTournamentPoint"/>, which keeps the game's DNA) plus its letters' rarity bonus
/// (<see cref="ArcadeTuning.RarityPointsPerTierSquared"/> × each letter's <see cref="LetterRarity">tier</see>²),
/// multiplied by its tiles' multipliers, the combo multiplier and Fever:
/// <c>total = round((base + rarity) × tiles × fever × combo / 100)</c>, rounded half up, in whole points.
/// </summary>
public sealed class ArcadeScoring
{
    private const int Hundred = 100;

    private readonly IScoringService _tournament;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeScoring"/> class.
    /// </summary>
    /// <param name="board">The board, whose length table and dice the scores follow.</param>
    /// <param name="tournament">The Tournament length table; the shipped <see cref="ScoringService"/> by default.</param>
    /// <param name="tuning">The points' scale; the shipped catalog's tuning when <see langword="null"/>.</param>
    public ArcadeScoring(GameMode board, IScoringService? tournament = null, ArcadeTuning? tuning = null)
    {
        Board = board;
        Rarity = LetterRarity.For(board);
        Tuning = tuning ?? ArcadeTuning.Shipped;
        _tournament = tournament ?? new ScoringService();
    }

    /// <summary>Gets the board.</summary>
    public GameMode Board { get; }

    /// <summary>Gets the board's letter rarity.</summary>
    public LetterRarity Rarity { get; }

    /// <summary>Gets the tuning the points are scaled by.</summary>
    public ArcadeTuning Tuning { get; }

    /// <summary>
    /// Gets a word's points before any multiplier: its base points and its rarity bonus.
    /// </summary>
    /// <param name="word">The word, upper case.</param>
    /// <returns>The points.</returns>
    public int PointsBeforeMultipliers(string word) => BasePointsOf(word) + RarityBonusOf(word);

    /// <summary>
    /// Gets a letter's rarity bonus.
    /// </summary>
    /// <param name="letter">The letter, in either case.</param>
    /// <returns><see cref="ArcadeTuning.RarityPointsPerTierSquared"/> × tier²; 0 for a character that is not a letter.</returns>
    public int RarityBonusOf(char letter)
    {
        int tier = Rarity.TierOf(letter);
        return Tuning.RarityPointsPerTierSquared * tier * tier;
    }

    /// <summary>
    /// Gets a word's rarity bonus: every letter's bonus added up.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The bonus points.</returns>
    public int RarityBonusOf(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        int total = 0;
        foreach (char letter in word)
        {
            total += RarityBonusOf(letter);
        }

        return total;
    }

    /// <summary>
    /// Scores a word.
    /// </summary>
    /// <param name="word">The word as resolved, upper case.</param>
    /// <param name="tiles">The tiles it was traced through.</param>
    /// <param name="comboHundredths">The combo multiplier in hundredths, at least 100.</param>
    /// <param name="feverMultiplier">The Fever multiplier, at least 1.</param>
    /// <returns>The score and how it was made up.</returns>
    public WordScore Score(string word, IEnumerable<ArcadeTile> tiles, int comboHundredths, int feverMultiplier)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentOutOfRangeException.ThrowIfLessThan(comboHundredths, Hundred);
        ArgumentOutOfRangeException.ThrowIfLessThan(feverMultiplier, 1);
        int basePoints = BasePointsOf(word);
        int rarity = RarityBonusOf(word);
        int tileMultiplier = tiles.Aggregate(1, (product, tile) => int.CreateSaturating((long)product * (tile.Modifier?.MultiplierFor(tile.ModifierState) ?? 1)));
        int tilePoints = int.CreateSaturating(((long)basePoints + rarity) * tileMultiplier);
        int feverPoints = int.CreateSaturating((long)tilePoints * feverMultiplier);
        int total = int.CreateSaturating((((long)feverPoints * comboHundredths) + (Hundred / 2)) / Hundred);
        return new WordScore(basePoints, rarity, tileMultiplier, comboHundredths, feverMultiplier, total);
    }

    private int BasePointsOf(string word) => _tournament.CalculateWordScore(word, Board) * Tuning.PointsPerTournamentPoint;
}
