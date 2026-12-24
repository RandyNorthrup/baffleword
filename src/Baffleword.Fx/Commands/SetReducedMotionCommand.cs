// <copyright file="SetReducedMotionCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Turns reduced motion on or off: no shake, hit-stop, flashes or overshoot, and about 35% of the particles.
/// </summary>
/// <param name="IsEnabled">Whether reduced motion is on.</param>
public sealed record SetReducedMotionCommand(bool IsEnabled) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.SetReducedMotion;
}
