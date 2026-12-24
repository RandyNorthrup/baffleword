// <copyright file="BoardCodeStatus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

/// <summary>
/// How far typed text is from a playable board code (<see cref="BoardCode.Check"/>).
/// </summary>
public enum BoardCodeStatus
{
    /// <summary>
    /// Nothing has been typed yet.
    /// </summary>
    Empty,

    /// <summary>
    /// Everything typed so far could start a board code, but some characters are still missing.
    /// </summary>
    Incomplete,

    /// <summary>
    /// The text can't be a board code: a character outside the alphabet, the wrong board size, too many characters or
    /// a check symbol that doesn't match (a typo).
    /// </summary>
    Invalid,

    /// <summary>
    /// The text is a complete board code whose check symbol matches.
    /// </summary>
    Valid,
}
