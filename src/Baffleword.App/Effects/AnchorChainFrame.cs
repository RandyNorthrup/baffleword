// <copyright file="AnchorChainFrame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// The Anchor's chain border laid out round a board (<see cref="AnchorChainLayout"/>): its pieces, and the scale of the
/// art in screen units per frame pixel.
/// </summary>
/// <param name="Pieces">The pieces, in the order they are drawn.</param>
/// <param name="Scale">The art's scale.</param>
public sealed record AnchorChainFrame(IReadOnlyList<AnchorChainPiece> Pieces, double Scale)
{
    /// <summary>Gets a border with nothing to draw.</summary>
    public static AnchorChainFrame Empty { get; } = new([], 0);
}
