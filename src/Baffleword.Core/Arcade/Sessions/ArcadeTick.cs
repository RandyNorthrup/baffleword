// <copyright file="ArcadeTick.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What happened while play time passed in an arcade session.
/// </summary>
public sealed record ArcadeTick
{
    /// <summary>Gets a tick in which nothing happened.</summary>
    public static ArcadeTick Quiet { get; } = new();

    /// <summary>Gets a value indicating whether the time ran out during this tick.</summary>
    public bool TimeUp { get; init; }

    /// <summary>Gets the number of the Endless wave that started during this tick, or <see langword="null"/>.</summary>
    public int? WaveStarted { get; init; }

    /// <summary>Gets a value indicating whether Fever ended during this tick.</summary>
    public bool FeverEnded { get; init; }

    /// <summary>Gets the combo steps idling drained.</summary>
    public int ComboStepsDrained { get; init; }

    /// <summary>Gets the effects the board's modifiers set off as time passed, in the order applied.</summary>
    public IReadOnlyList<AppliedModifierEffect> Effects { get; init; } = [];

    /// <summary>Gets the weather announced, started and ended, in order.</summary>
    public IReadOnlyList<WeatherNotice> Weather { get; init; } = [];

    /// <summary>
    /// Gets every move the tick made (a board turn's), by tile id, from the square each tile left to the one it took,
    /// in the order they happened.
    /// </summary>
    public IReadOnlyList<TileMove> Moves { get; init; } = [];

    /// <summary>Gets the boss fight's moments in the tick: the telegraphs it started and the attacks it made.</summary>
    public IReadOnlyList<BossNotice> Boss { get; init; } = [];

    /// <summary>Gets encounter actions, rewards and discovery events.</summary>
    public IReadOnlyList<VisitNotice> Visits { get; init; } = [];

    /// <summary>Gets a value indicating whether visitor effects changed the board.</summary>
    public bool VisitChanged { get; init; }
}
