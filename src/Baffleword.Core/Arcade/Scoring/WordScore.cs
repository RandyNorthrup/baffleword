// <copyright file="WordScore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How an arcade word scored: the base points of its length, its letters' rarity bonus, and the
/// multipliers of its tiles, the combo meter and Fever.
/// </summary>
/// <param name="BasePoints">The Tournament length table's points, times <see cref="ArcadeTuning.PointsPerTournamentPoint"/>.</param>
/// <param name="RarityBonus">The letters' rarity bonus (<see cref="LetterRarity"/>).</param>
/// <param name="TileMultiplier">The product of the word's tiles' multipliers (Gold is ×2 each).</param>
/// <param name="ComboHundredths">The combo multiplier in hundredths: 100 is ×1.0, 300 is ×3.0.</param>
/// <param name="FeverMultiplier">2 during Fever, otherwise 1.</param>
/// <param name="Total">The points the word adds to the score.</param>
public sealed record WordScore(int BasePoints, int RarityBonus, int TileMultiplier, int ComboHundredths, int FeverMultiplier, int Total)
{
    /// <summary>Gets the multiplier contributed by an aurora or rainbow.</summary>
    public int EventMultiplier { get; init; } = 1;
}
