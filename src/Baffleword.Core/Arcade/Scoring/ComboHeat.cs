// <copyright file="ComboHeat.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How hot the combo meter is, for the HUD's color.
/// </summary>
public enum ComboHeat
{
    /// <summary>×1.0 to ×1.5: blue.</summary>
    Cool,

    /// <summary>×1.75 to ×2.25: orange.</summary>
    Warm,

    /// <summary>×2.5 and ×2.75: red-hot.</summary>
    Hot,

    /// <summary>×3.0, the full meter: white-hot.</summary>
    WhiteHot,
}
