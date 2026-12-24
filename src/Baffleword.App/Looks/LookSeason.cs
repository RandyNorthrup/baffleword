// <copyright file="LookSeason.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The seasons a seasonal scape belongs to (look.json spells them in camel case: <c>marigoldNight</c>). The game knows
/// each season's window on the calendar, so a look only names its season.
/// </summary>
public enum LookSeason
{
    /// <summary>Carnival: from late January to Ash Wednesday.</summary>
    Carnival,

    /// <summary>Marigold Night: from late October to 2 November.</summary>
    MarigoldNight,
}
