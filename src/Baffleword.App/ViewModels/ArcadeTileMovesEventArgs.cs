// <copyright file="ArcadeTileMovesEventArgs.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// Tiles moved to new squares without a word (a board turn, a Swap), or spinners turned their letters, for the screen to
/// animate.
/// </summary>
public sealed class ArcadeTileMovesEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeTileMovesEventArgs"/> class.
    /// </summary>
    /// <param name="moves">The tiles that moved.</param>
    /// <param name="flipped">The ids of the spinners that turned their letters.</param>
    public ArcadeTileMovesEventArgs(IReadOnlyList<TileMove> moves, IReadOnlyList<int> flipped)
    {
        Moves = moves ?? throw new ArgumentNullException(nameof(moves));
        Flipped = flipped ?? throw new ArgumentNullException(nameof(flipped));
    }

    /// <summary>Gets the tiles that moved.</summary>
    public IReadOnlyList<TileMove> Moves { get; }

    /// <summary>Gets the ids of the spinners that turned their letters.</summary>
    public IReadOnlyList<int> Flipped { get; }
}
