// <copyright file="FrameFill.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// How a 9-slice frame fills the space between its corners: its edges along their length, its center both ways.
/// </summary>
public enum FrameFill
{
    /// <summary>The piece stretches to fill the space.</summary>
    Stretch,

    /// <summary>The piece repeats at its own size, the last repeat cut to fit.</summary>
    Tile,
}
