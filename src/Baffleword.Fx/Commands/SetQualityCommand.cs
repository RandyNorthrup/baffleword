// <copyright file="SetQualityCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Changes the effects-quality preference.
/// </summary>
/// <param name="Mode">The new preference.</param>
public sealed record SetQualityCommand(FxQualityMode Mode) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.SetQuality;
}
