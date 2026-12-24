// <copyright file="TitleEdges.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The frame edges a title sprite is pinned to: when a screen's aspect ratio crops one of them away, the sprite moves
/// inward with it (see <see cref="Title.TitleLayout"/>).
/// </summary>
[Flags]
public enum TitleEdges
{
    /// <summary>Pinned to no edge: the sprite stays where the layout puts it.</summary>
    None = 0,

    /// <summary>The left edge.</summary>
    Left = 1,

    /// <summary>The top edge.</summary>
    Top = 2,

    /// <summary>The right edge.</summary>
    Right = 4,

    /// <summary>The bottom edge.</summary>
    Bottom = 8,
}
