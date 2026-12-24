// <copyright file="ArcadeWordStatus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What became of a traced path in an arcade session.
/// </summary>
public enum ArcadeWordStatus
{
    /// <summary>A valid new word: it scored, its tiles burst and the board cascaded.</summary>
    Valid,

    /// <summary>Fewer letters than the board's minimum: feedback only, nothing else changes.</summary>
    TooShort,

    /// <summary>Not in the dictionary (with any letter on its wildcards): the combo meter drains.</summary>
    NotAWord,

    /// <summary>A word the session already found (with every wildcard letter that makes one): nothing changes.</summary>
    AlreadyFound,

    /// <summary>A path the board can't trace (off the board, not adjacent, a tile twice, or a blocked tile).</summary>
    Rejected,

    /// <summary>The session has ended; nothing more counts.</summary>
    SessionOver,
}
