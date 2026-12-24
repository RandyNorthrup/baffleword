// <copyright file="HintTrailCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// A hint reveals part or all of a word's path: a ghost trail draws itself tile by tile (all at once with reduced
/// motion), holds briefly and fades. It never touches the selection trail.
/// </summary>
/// <param name="Points">The path points (tile centers) in tracing order.</param>
/// <param name="UnitSize">The tile edge length that scales the trail width.</param>
public sealed record HintTrailCommand(ImmutableArray<FxPoint> Points, float UnitSize) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.HintTrail;
}
