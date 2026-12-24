// <copyright file="ClearEffectsCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Stops every running effect at once, for example on pause or round end.
/// </summary>
public sealed record ClearEffectsCommand : FxCommand
{
    /// <summary>Gets the shared instance; the command carries no data.</summary>
    public static ClearEffectsCommand Instance { get; } = new();

    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.ClearEffects;
}
