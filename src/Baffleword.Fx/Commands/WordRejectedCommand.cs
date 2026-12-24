// <copyright file="WordRejectedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// A submitted word was rejected: the tiles shake their heads (static outline under reduced motion).
/// </summary>
/// <param name="Tiles">The rejected word's tiles in selection order.</param>
public sealed record WordRejectedCommand(ImmutableArray<FxRect> Tiles) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.WordRejected;
}
