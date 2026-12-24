// <copyright file="ModifierContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// What a tile modifier's hook sees: the board as it is, the square and tile the modifier sits on (with its state),
/// the word that triggered the hook and the session's modifier random stream. Hooks read it and return
/// <see cref="ModifierEffect"/>s; they never change the board themselves.
/// </summary>
public sealed record ModifierContext
{
    /// <summary>Gets the board, before the word's tiles burst.</summary>
    public required ArcadeBoard Board { get; init; }

    /// <summary>Gets the square the modifier's tile is on.</summary>
    public required TilePosition Position { get; init; }

    /// <summary>Gets the modifier's tile, with its <see cref="ArcadeTile.ModifierState"/>.</summary>
    public required ArcadeTile Tile { get; init; }

    /// <summary>Gets the traced path of the word that triggered the hook; empty for a tick.</summary>
    public IReadOnlyList<TilePosition> Path { get; init; } = [];

    /// <summary>Gets the word that triggered the hook, as resolved; empty for a tick.</summary>
    public string Word { get; init; } = string.Empty;

    /// <summary>
    /// Gets the session's spread stream (<see cref="ArcadeSeeds.SpreadStream"/>): seeded, so a modifier that draws from it
    /// (a vine choosing where to spread, a Gem's consumable) plays the same way for the same seed and the same moves,
    /// and never shifts the spawn stream's draws.
    /// </summary>
    public required IRandomSource Random { get; init; }

    /// <summary>Gets the tuning the session plays by; its <see cref="ArcadeTuning.Tiles"/> holds the tiles' numbers.</summary>
    public ArcadeTuning Tuning { get; init; } = ArcadeTuning.Shipped;
}
