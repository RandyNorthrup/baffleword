// <copyright file="TileDisplay.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Setup;
using Baffleword.Core.Variants;

/// <summary>
/// How a round's tiles show their letters: plainly, as numbers (<see cref="GameVariants.Numbers"/>), or as cipher
/// symbols (<see cref="GameVariants.Cipher"/>) from the round's puzzle, with the sizes a cipher tile draws at.
/// </summary>
/// <param name="Variant">The display variant: None, Numbers or Cipher.</param>
/// <param name="Cipher">The round's cipher puzzle; required for Cipher.</param>
/// <param name="FontSize">The tile font size.</param>
/// <param name="SymbolSize">The edge of a symbol on a one-letter tile.</param>
/// <param name="PairSymbolSize">The edge of each symbol on a two-letter tile.</param>
/// <param name="MarkSize">The edge of a revealed letter's corner mark on a one-letter tile.</param>
/// <param name="PairMarkSize">The edge of each corner mark on a two-letter tile.</param>
internal sealed record TileDisplay(
    GameVariants Variant,
    CipherBoard? Cipher,
    double FontSize,
    double SymbolSize,
    double PairSymbolSize,
    double MarkSize,
    double PairMarkSize)
{
    /// <summary>Gets the plain display: every tile shows its letters.</summary>
    public static TileDisplay Letters { get; } = new(GameVariants.None, null, 0, 0, 0, 0, 0);
}
