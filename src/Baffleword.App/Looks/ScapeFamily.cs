// <copyright file="ScapeFamily.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The play styles that each have a scape choice of their own. Custom shares Casual's scape and Practice (a replay
/// of a Daily's board) shares the Daily's (see <see cref="ScapeFamilies.Of"/>).
/// </summary>
public enum ScapeFamily
{
    /// <summary>Tournament rounds, Variants cards and board codes included.</summary>
    Tournament,

    /// <summary>Casual and Custom rounds.</summary>
    Casual,

    /// <summary>The Daily and its Practice.</summary>
    Daily,
}
