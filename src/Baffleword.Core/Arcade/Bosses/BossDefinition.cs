// <copyright file="BossDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A boss, as the catalog gives it: its world, its HP, its telegraph and its two phases (the second from below half its
/// HP), with the fight-back numbers its attacks need.
/// </summary>
public sealed record BossDefinition
{
    /// <summary>The share of its HP below which a boss enters phase 2.</summary>
    public const double PhaseTwoShare = 0.5;

    /// <summary>The shortest telegraph a boss may give before an attack.</summary>
    public static readonly TimeSpan ShortestTelegraph = TimeSpan.FromSeconds(1.5);

    /// <summary>Gets the boss's id, such as <c>mole-king</c> (its intro card's and sprite pack's name).</summary>
    public required string Id { get; init; }

    /// <summary>Gets the boss's name, such as "Mole King".</summary>
    public required string Name { get; init; }

    /// <summary>Gets the id of the world whose last level it is.</summary>
    public required string World { get; init; }

    /// <summary>Gets its HP at the start of the fight.</summary>
    public required int Hp { get; init; }

    /// <summary>Gets how long it telegraphs before each attack (the Fire Dragon's inhale is its telegraph).</summary>
    public required TimeSpan Telegraph { get; init; }

    /// <summary>Gets its phases: phase 1, then phase 2 from below half its HP.</summary>
    public required IReadOnlyList<BossPhaseDefinition> Phases { get; init; }

    /// <summary>Gets the bonus damage a valid word next to a hole deals (the Mole King's bonk); 0 when it has no holes.</summary>
    public int BonkDamage { get; init; }

    /// <summary>Gets the shortest word that interrupts its telegraph (the Fire Dragon's inhale); 0 when none does.</summary>
    public int InterruptLetters { get; init; }

    /// <summary>Gets the bonus damage an interrupting word deals.</summary>
    public int InterruptDamage { get; init; }

    /// <summary>Gets how long a burned tile flames before it turns to Ash.</summary>
    public TimeSpan FlameTime { get; init; }

    /// <summary>Gets the points a word scores for each flaming tile it uses.</summary>
    public int FlameBonus { get; init; }

    /// <summary>Gets the HP below which the boss is in phase 2.</summary>
    public int PhaseTwoHp => (int)Math.Ceiling(Hp * PhaseTwoShare);
}
