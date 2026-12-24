// <copyright file="ArcadeBoardGoalKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Optional objectives that add points to a normal Arcade stage.</summary>
public enum ArcadeBoardGoalKind
{
    /// <summary>The stage has its usual target.</summary>
    None,

    /// <summary>A reachable word is described by its first letter and length.</summary>
    GoldenWord,

    /// <summary>Use every space at least once.</summary>
    LightBoard,
}
