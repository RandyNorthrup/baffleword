// <copyright file="SceneCropAxis.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// Which edges of the master image a cover crop cuts away.
/// </summary>
public enum SceneCropAxis
{
    /// <summary>The screen has the master's aspect ratio: nothing is cut.</summary>
    None,

    /// <summary>The screen is narrower than the master (4:3 on a 3:2 master): the sides are cut.</summary>
    Sides,

    /// <summary>The screen is wider than the master (16:9 or 16:10 on a 3:2 master): the top and bottom are cut.</summary>
    TopAndBottom,
}
