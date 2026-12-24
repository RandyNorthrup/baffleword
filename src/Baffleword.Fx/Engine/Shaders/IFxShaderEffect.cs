// <copyright file="IFxShaderEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// A pluggable shader effect. Implementations compile once and build cheap shader instances; the engine caches the
/// instances by quantized parameters, so an effect is asked for each distinct parameter set only once.
/// </summary>
public interface IFxShaderEffect : IDisposable
{
    /// <summary>Gets the unique effect name used to look it up.</summary>
    string Name { get; }

    /// <summary>
    /// Builds a shader for the parameters. The shader draws in local space, with the rectangle at the origin.
    /// </summary>
    /// <param name="parameters">The parameters.</param>
    /// <returns>A new shader owned by the caller.</returns>
    SKShader CreateShader(in FxShaderParameters parameters);
}
