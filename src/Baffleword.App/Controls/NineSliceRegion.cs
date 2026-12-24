// <copyright file="NineSliceRegion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

/// <summary>
/// The nine pieces of a 9-slice frame, row by row.
/// </summary>
public enum NineSliceRegion
{
    /// <summary>The top-left corner.</summary>
    TopLeft,

    /// <summary>The top edge.</summary>
    Top,

    /// <summary>The top-right corner.</summary>
    TopRight,

    /// <summary>The left edge.</summary>
    Left,

    /// <summary>The center.</summary>
    Center,

    /// <summary>The right edge.</summary>
    Right,

    /// <summary>The bottom-left corner.</summary>
    BottomLeft,

    /// <summary>The bottom edge.</summary>
    Bottom,

    /// <summary>The bottom-right corner.</summary>
    BottomRight,
}
