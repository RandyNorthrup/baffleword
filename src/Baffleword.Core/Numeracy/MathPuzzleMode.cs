// <copyright file="MathPuzzleMode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

/// <summary>The math game played on a board.</summary>
public enum MathPuzzleMode
{
    /// <summary>Trace a sum from the target list.</summary>
    SumHunt,

    /// <summary>Trace a true equation.</summary>
    EquationPath,

    /// <summary>Build expressions for one target.</summary>
    MakeTheTarget,

    /// <summary>Find words whose letter values match a target.</summary>
    WordSums,
}
