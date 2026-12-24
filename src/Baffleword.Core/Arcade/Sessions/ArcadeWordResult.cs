// <copyright file="ArcadeWordResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What one traced path did in an arcade session, with everything the screen animates: the score and its make-up, the
/// special tiles used, the modifier effects applied, the time added, the combo meter before and after, whether Fever
/// started, and the cascade.
/// </summary>
public sealed record ArcadeWordResult
{
    /// <summary>Gets what became of the path.</summary>
    public required ArcadeWordStatus Status { get; init; }

    /// <summary>
    /// Gets the word as resolved, upper case: the valid word, or for a refused one the letters traced (a wildcard as
    /// <c>?</c>); empty for a rejected path.
    /// </summary>
    public string Word { get; init; } = string.Empty;

    /// <summary>Gets the traced path.</summary>
    public IReadOnlyList<TilePosition> Path { get; init; } = [];

    /// <summary>Gets how a valid word scored; <see langword="null"/> otherwise.</summary>
    public WordScore? Score { get; init; }

    /// <summary>Gets the special tiles a valid word used, in path order.</summary>
    public IReadOnlyList<UsedModifier> UsedModifiers { get; init; } = [];

    /// <summary>Gets the modifier effects the word set off, in the order they were applied.</summary>
    public IReadOnlyList<AppliedModifierEffect> Effects { get; init; } = [];

    /// <summary>Gets the clock time the word added (Endless, and modifier bonuses).</summary>
    public TimeSpan TimeAdded { get; init; }

    /// <summary>Gets the combo meter's steps before the word.</summary>
    public int ComboStepsBefore { get; init; }

    /// <summary>Gets the combo meter's steps after the word.</summary>
    public int ComboStepsAfter { get; init; }

    /// <summary>Gets a value indicating whether the word started a new Fever (a refresh during Fever is not one).</summary>
    public bool FeverStarted { get; init; }

    /// <summary>Gets the cascade a valid word caused; <see cref="CascadeResult.None"/> otherwise.</summary>
    public CascadeResult Cascade { get; init; } = CascadeResult.None;

    /// <summary>Gets how many of the word's tiles a wind gust turned within <see cref="TileTuning.FreshFlipTime"/>.</summary>
    public int FreshlyFlippedTiles { get; init; }

    /// <summary>Gets the points actually awarded, including tile and spell bonuses.</summary>
    public int PointsAwarded { get; init; }

    /// <summary>Gets the elemental spell that this word cast.</summary>
    public SpellCast? Spell { get; init; }

    /// <summary>Gets a value indicating whether this word completed a ten-word streak without an intervening hazard.</summary>
    public bool PerfectCascade { get; init; }

    /// <summary>Gets the optional board goal completed by this trace.</summary>
    public ArcadeBoardGoalKind CompletedGoal { get; init; }

    /// <summary>Gets a value indicating whether this word escaped the idol's rolling boulder.</summary>
    public bool EscapedBoulder { get; init; }

    /// <summary>Gets what the word did to the boss, on a boss level; <see langword="null"/> otherwise.</summary>
    public BossHit? Boss { get; init; }

    /// <summary>Gets a value indicating whether the word was valid.</summary>
    public bool IsValid => Status == ArcadeWordStatus.Valid;

    /// <summary>Gets encounter actions, rewards and discovery events.</summary>
    public IReadOnlyList<VisitNotice> Visits { get; init; } = [];
}
