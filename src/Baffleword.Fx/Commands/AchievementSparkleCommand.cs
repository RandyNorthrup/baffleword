// <copyright file="AchievementSparkleCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A gold sparkle burst, for example behind an achievement badge.
/// </summary>
/// <param name="Position">The burst center.</param>
/// <param name="UnitSize">The reference size that scales the burst.</param>
public sealed record AchievementSparkleCommand(FxPoint Position, float UnitSize) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.AchievementSparkle;
}
