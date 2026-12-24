// <copyright file="WordAcceptedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// A submitted word was accepted: sparkle burst on every tile and confetti scaled by word length.
/// </summary>
/// <param name="Tiles">The word's tiles in selection order.</param>
/// <param name="WordLength">The number of letters; longer words get a bigger burst.</param>
/// <param name="Score">The points awarded.</param>
public sealed record WordAcceptedCommand(ImmutableArray<FxRect> Tiles, int WordLength, int Score) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.WordAccepted;
}
