// <copyright file="MathPractice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

/// <summary>Optional offline practice rules.</summary>
public enum MathPractice
{
    /// <summary>Standard rules.</summary>
    None,

    /// <summary>Untimed, guided Sum Hunt.</summary>
    Kids,

    /// <summary>Find different ways to make ten.</summary>
    MakeTen,

    /// <summary>Find sums up to twenty.</summary>
    AddToTwenty,

    /// <summary>Find products from the two-to-ten times tables.</summary>
    TimesTables,
}
