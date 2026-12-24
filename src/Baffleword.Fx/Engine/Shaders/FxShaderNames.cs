// <copyright file="FxShaderNames.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Names of the built-in shader effects.
/// </summary>
public static class FxShaderNames
{
    /// <summary>A traveling diagonal light band with glitter, clipped to a rounded rectangle.</summary>
    public const string Shimmer = "shimmer";

    /// <summary>A soft outer glow and inner rim around a rounded rectangle: a one-pass bloom approximation.</summary>
    public const string Glow = "glow";
}
