// <copyright file="ConsumableUse.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What using a consumable did to a session, for the screen to show.
/// </summary>
public sealed record ConsumableUse
{
    /// <summary>Gets the consumable.</summary>
    public required ConsumableDefinition Consumable { get; init; }

    /// <summary>Gets how it ended.</summary>
    public required ConsumableUseStatus Status { get; init; }

    /// <summary>Gets the clock time it added (+15 s); zero otherwise, and less than asked when Endless's maximum caps it.</summary>
    /// <remarks>A +15 s on a clock already at its maximum is refused (<see cref="ConsumableUseStatus.ClockFull"/>).</remarks>
    public TimeSpan TimeAdded { get; init; }

    /// <summary>Gets what a Shake rolled again, or <see langword="null"/>.</summary>
    public ShakeResult? Shake { get; init; }

    /// <summary>Gets the word a Hint found, or <see langword="null"/>.</summary>
    public ArcadeHint? Hint { get; init; }

    /// <summary>Gets the tiles Torch or Shears cleared, or <see langword="null"/>.</summary>
    public ClearedTiles? Cleared { get; init; }

    /// <summary>Gets a value indicating whether its effect applied (so it is taken from the bank).</summary>
    public bool IsUsed => Status == ConsumableUseStatus.Used;

    /// <summary>Gets the water Pump drained, when it was used.</summary>
    public WaterChangedEffect? Drained { get; init; }

    /// <summary>Gets the tiles a targeted consumable took, in the order picked, or none.</summary>
    public IReadOnlyList<TilePosition> Picked { get; init; } = [];

    /// <summary>Gets the tiles a Swap moved, or none.</summary>
    public IReadOnlyList<TileMove> Moves { get; init; } = [];

    /// <summary>Gets the cascade a Hammer's smash set off, or <see langword="null"/>.</summary>
    public CascadeResult? Cascade { get; init; }

    /// <summary>Gets the visitor's response to the tool.</summary>
    public IReadOnlyList<VisitNotice> Visits { get; init; } = [];
}
