// <copyright file="MathDifficulty.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

/// <summary>Difficulty of the math board.</summary>
public enum MathDifficulty
{
    /// <summary>Small digits and addition.</summary>
    Easy,

    /// <summary>Larger numbers and subtraction.</summary>
    Medium,

    /// <summary>All four arithmetic operators.</summary>
    Hard,
}
