// <copyright file="WordLengthGroup.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

/// <summary>
/// The words of one length on a board: how many there are and how many the player has found, for the Casual
/// "6 letters · 2 left" panel.
/// </summary>
/// <param name="Length">The number of letters (a QU tile counts as two).</param>
/// <param name="Total">The number of words of this length on the board.</param>
/// <param name="Found">The number of them the player has found.</param>
public sealed record WordLengthGroup(int Length, int Total, int Found)
{
    /// <summary>
    /// Gets the number of words of this length still to find; never negative.
    /// </summary>
    public int Remaining => Math.Max(0, Total - Found);

    /// <summary>
    /// Gets a value indicating whether every word of this length has been found.
    /// </summary>
    public bool IsComplete => Remaining == 0;
}
