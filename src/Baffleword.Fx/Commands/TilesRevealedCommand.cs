// <copyright file="TilesRevealedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// A found word revealed letters of a Cipher round: every tile showing one of them pops a ring and a few sparkles, one
/// after another, as its symbol turns into its letter.
/// </summary>
/// <param name="Tiles">The revealed tiles, in the order they reveal.</param>
public sealed record TilesRevealedCommand(ImmutableArray<FxRect> Tiles) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.TilesRevealed;
}
