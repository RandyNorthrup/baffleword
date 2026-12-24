// <copyright file="TrailPhase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The life cycle of the selection trail.
/// </summary>
internal enum TrailPhase
{
    /// <summary>Nothing to draw.</summary>
    Hidden,

    /// <summary>Following the selection path.</summary>
    Active,

    /// <summary>Fading out after the path was released.</summary>
    Releasing,
}
