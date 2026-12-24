// <copyright file="PathUpdatedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// The selection path changed: the glow trail follows the points; an empty path fades the trail out.
/// </summary>
/// <param name="Points">The path points (tile centers) in selection order.</param>
/// <param name="UnitSize">The tile edge length that scales the trail width.</param>
public sealed record PathUpdatedCommand(ImmutableArray<FxPoint> Points, float UnitSize) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.PathUpdated;
}
