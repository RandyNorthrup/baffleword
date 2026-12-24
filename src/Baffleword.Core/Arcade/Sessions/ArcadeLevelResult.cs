// <copyright file="ArcadeLevelResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How one Level Run level went.
/// </summary>
public sealed record ArcadeLevelResult
{
    /// <summary>The combo multiplier with no combo built, in hundredths: ×1.0.</summary>
    public const int NoCombo = 100;

    /// <summary>Gets the world's id.</summary>
    public required string WorldId { get; init; }

    /// <summary>Gets the level's number in its world.</summary>
    public required int Level { get; init; }

    /// <summary>Gets the final score.</summary>
    public required int Score { get; init; }

    /// <summary>Gets the stars earned: 0 when the target was missed.</summary>
    public required int Stars { get; init; }

    /// <summary>Gets the number of words found.</summary>
    public int WordsFound { get; init; }

    /// <summary>Gets the longest word found, or an empty string.</summary>
    public string LongestWord { get; init; } = string.Empty;

    /// <summary>Gets the highest combo multiplier reached, in hundredths.</summary>
    public int BestComboHundredths { get; init; } = NoCombo;

    /// <summary>Gets how many Fevers started.</summary>
    public int Fevers { get; init; }

    /// <summary>Gets the letters the level's words used (<see cref="ArcadeLetters"/>).</summary>
    public string LettersUsed { get; init; } = string.Empty;

    /// <summary>Gets the coins tile modifiers awarded.</summary>
    public int CoinsEarned { get; init; }

    /// <summary>Gets the play time.</summary>
    public TimeSpan PlayTime { get; init; }

    /// <summary>Gets the share of the board overgrown with vines when the level ended, from 0 to 1 (Jungle Escape).</summary>
    public double OvergrownShare { get; init; }

    /// <summary>Gets the Ash tiles on the board as the level ended (Lava Hopper).</summary>
    public int AshTiles { get; init; }

    /// <summary>Gets a value indicating whether the flood's water was at its highest as the level ended (Deep Diver).</summary>
    public bool FloodAtItsHighest { get; init; }

    /// <summary>Gets a value indicating whether the level's boss was beaten.</summary>
    public bool BossDefeated { get; init; }

    /// <summary>Gets a value indicating whether this was the boss's first defeat, which pays its loot.</summary>
    public bool FirstBossDefeat { get; init; }

    /// <summary>Gets the consumables used in the level.</summary>
    public int ConsumablesUsed { get; init; }

    /// <summary>Gets a value indicating whether the level was played on after a Continue.</summary>
    public bool Continued { get; init; }

    /// <summary>Gets a value indicating whether the level was cleared (at least one star).</summary>
    public bool Cleared => Stars > 0;
}
