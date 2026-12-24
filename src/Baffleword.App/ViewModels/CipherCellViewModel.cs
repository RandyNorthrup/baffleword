// <copyright file="CipherCellViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Variants;

/// <summary>
/// One letter of a tile in a Cipher round: its symbol until the letter is revealed, then the letter with the symbol as
/// a small corner mark. A two-letter tile (QU, TH...) has two cells.
/// </summary>
public sealed class CipherCellViewModel : ViewModelBase
{
    private bool _isRevealed;
    private bool _isTileSelected;

    /// <summary>
    /// Initializes a new instance of the <see cref="CipherCellViewModel"/> class.
    /// </summary>
    /// <param name="letter">The letter, upper case.</param>
    /// <param name="symbol">The letter's symbol in the round's key, 0 to 25.</param>
    /// <param name="isRevealed">Whether the letter is revealed already.</param>
    /// <param name="symbolSize">The edge of the symbol drawn in the tile.</param>
    /// <param name="markSize">The edge of the corner mark shown once the letter is revealed.</param>
    /// <param name="fontSize">The font size of the revealed letter.</param>
    public CipherCellViewModel(char letter, int symbol, bool isRevealed, double symbolSize, double markSize, double fontSize)
    {
        Letter = char.ToUpperInvariant(letter);
        Symbol = symbol;
        SymbolName = CipherSymbols.NameOf(symbol);
        _isRevealed = isRevealed;
        SymbolSize = symbolSize;
        MarkSize = markSize;
        FontSize = fontSize;
    }

    /// <summary>Gets the letter, upper case.</summary>
    public char Letter { get; }

    /// <summary>Gets the letter as text; shown only once it is revealed.</summary>
    public string LetterText => Letter.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the letter's symbol, 0 to 25.</summary>
    public int Symbol { get; }

    /// <summary>Gets the symbol's spoken name, for example "hourglass".</summary>
    public string SymbolName { get; }

    /// <summary>Gets the edge of the symbol drawn in the tile.</summary>
    public double SymbolSize { get; }

    /// <summary>Gets the edge of the corner mark.</summary>
    public double MarkSize { get; }

    /// <summary>Gets the font size of the revealed letter.</summary>
    public double FontSize { get; }

    /// <summary>
    /// Gets a value indicating whether the letter is revealed: the tile shows the letter, with the symbol in its corner.
    /// </summary>
    public bool IsRevealed
    {
        get
        {
            return _isRevealed;
        }

        internal set
        {
            if (SetProperty(ref _isRevealed, value))
            {
                OnPropertyChanged(nameof(IsHidden));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets a value indicating whether the letter is still hidden: the tile shows only its symbol.</summary>
    public bool IsHidden => !IsRevealed;

    /// <summary>Gets a value indicating whether the cell's tile is part of the current selection.</summary>
    public bool IsTileSelected
    {
        get => _isTileSelected;
        internal set => SetProperty(ref _isTileSelected, value);
    }

    /// <summary>
    /// Gets what a screen reader says for the cell: the letter once revealed, otherwise only its symbol, so the letter is
    /// never given away.
    /// </summary>
    public string SpokenName => IsRevealed ? LetterText : SymbolName + " symbol";
}
