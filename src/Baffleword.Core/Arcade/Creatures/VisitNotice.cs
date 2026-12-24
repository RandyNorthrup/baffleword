// <copyright file="VisitNotice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>A single encounter action, including its score, loot and achievement signals.</summary>
/// <param name="Creature">The visitor.</param>
/// <param name="Phase">The visual and sound cue.</param>
/// <param name="Text">Feedback for the player.</param>
public sealed record VisitNotice(RoamingCreature Creature, VisitPhase Phase, string Text)
{
    /// <summary>Gets the event number unique within this stage.</summary>
    public int Number { get; init; }

    /// <summary>Gets a value indicating whether a word interrupted or hurt the visitor.</summary>
    public bool Hit { get; init; }

    /// <summary>Gets a value indicating whether the shield absorbed this strike.</summary>
    public bool Blocked { get; init; }

    /// <summary>Gets the awarded points.</summary>
    public int Points { get; init; }

    /// <summary>Gets the awarded coins.</summary>
    public int Coins { get; init; }

    /// <summary>Gets the keepsakes to add to the permanent collection.</summary>
    public int Relics { get; init; }

    /// <summary>Gets a value indicating whether a consumable is awarded.</summary>
    public bool Charge { get; init; }

    /// <summary>Gets additional Gem charges recovered from theft.</summary>
    public int ReturnedGems { get; init; }

    /// <summary>Gets the actual events to count.</summary>
    public IReadOnlyList<ArcadeCounterEvent> Counters { get; init; } = [];
}
