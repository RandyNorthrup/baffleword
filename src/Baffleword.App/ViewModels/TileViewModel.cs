// <copyright file="TileViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;

/// <summary>
/// ViewModel for a single board tile supporting drag selection. <see cref="Row"/> and <see cref="Column"/> are the
/// tile's logical position, which adjacency and selection always use; <see cref="DisplayRow"/> and
/// <see cref="DisplayColumn"/> are where it is shown after the board is rotated.
/// </summary>
/// <remarks>
/// <see cref="Letter"/> is always the tile's real letters, which tracing builds words from. What the tile shows depends
/// on the round's display variant: the letters, their numbers (<see cref="DisplayText"/>, Numbers), or one cipher cell
/// per letter (<see cref="CipherCells"/>, Cipher), each a symbol until its letter is revealed. In a Cipher round
/// nothing on the tile, its spoken name included, gives away a letter that is not revealed.
/// </remarks>
public sealed class TileViewModel : ViewModelBase
{
    private bool _isSelected;
    private int _selectionOrder;
    private int _displayRow;
    private int _displayColumn;
    private bool _isHintStart;
    private bool _isHintNext;

    /// <summary>
    /// Initializes a new instance of the <see cref="TileViewModel"/> class that shows its letters.
    /// </summary>
    /// <param name="letter">The letter displayed on this tile.</param>
    /// <param name="row">The row position.</param>
    /// <param name="column">The column position.</param>
    /// <param name="isBlocked">Whether this tile is a blocked position.</param>
    public TileViewModel(string letter, int row, int column, bool isBlocked = false)
        : this(letter, row, column, isBlocked, TileDisplay.Letters)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TileViewModel"/> class that shows its letters the round's way.
    /// </summary>
    /// <param name="letter">The tile's letters.</param>
    /// <param name="row">The row position.</param>
    /// <param name="column">The column position.</param>
    /// <param name="isBlocked">Whether this tile is a blocked position.</param>
    /// <param name="display">How the round shows its letters.</param>
    internal TileViewModel(string letter, int row, int column, bool isBlocked, TileDisplay display)
    {
        ArgumentNullException.ThrowIfNull(letter);
        ArgumentNullException.ThrowIfNull(display);
        Letter = letter;
        Row = row;
        Column = column;
        IsBlocked = isBlocked;
        _displayRow = row;
        _displayColumn = column;

        bool hasLetters = !isBlocked && letter.Length > 0;
        IsNumbers = display.Variant == GameVariants.Numbers && hasLetters;
        IsCipher = display.Variant == GameVariants.Cipher && hasLetters && display.Cipher is not null;
        DisplayText = (IsNumbers, IsCipher) switch
        {
            (true, _) => NumbersVariant.FaceText(letter),
            (_, true) => string.Empty,
            _ => letter,
        };

        CipherCells = IsCipher ? CreateCells(letter, display) : [];
    }

    /// <summary>
    /// Gets the tile's letters (for example "A" or "QU"). Words are built from these, whatever the tile shows.
    /// </summary>
    public string Letter { get; }

    /// <summary>
    /// Gets the text the tile shows: its letters, or in a Numbers round their numbers (<c>20·8</c> for TH). Empty in a
    /// Cipher round, whose tiles show <see cref="CipherCells"/> instead.
    /// </summary>
    public string DisplayText { get; }

    /// <summary>
    /// Gets a value indicating whether the tile shows its letters as numbers.
    /// </summary>
    public bool IsNumbers { get; }

    /// <summary>
    /// Gets a value indicating whether the tile shows cipher cells.
    /// </summary>
    public bool IsCipher { get; }

    /// <summary>
    /// Gets a value indicating whether the tile shows text (<see cref="DisplayText"/>): every tile outside a Cipher round.
    /// </summary>
    public bool ShowsText => !IsCipher;

    /// <summary>
    /// Gets the tile's cipher cells, one per letter; empty outside a Cipher round.
    /// </summary>
    public IReadOnlyList<CipherCellViewModel> CipherCells { get; }

    /// <summary>
    /// Gets what a screen reader says for the tile: its letters; in a Numbers round their numbers; in a Cipher round
    /// each letter once revealed and each hidden letter's symbol name.
    /// </summary>
    public string SpokenName
    {
        get
        {
            if (IsCipher)
            {
                return string.Join(" and ", CipherCells.Select(cell => cell.SpokenName));
            }

            return IsNumbers ? DisplayText.Replace(NumbersVariant.LetterSeparator.ToString(CultureInfo.InvariantCulture), " and ", StringComparison.Ordinal) : Letter;
        }
    }

    /// <summary>
    /// Gets a value indicating whether any letter of the tile is still hidden (Cipher rounds).
    /// </summary>
    public bool HasHiddenLetter => CipherCells.Any(cell => cell.IsHidden);

    /// <summary>
    /// Gets the row position.
    /// </summary>
    public int Row { get; }

    /// <summary>
    /// Gets the column position.
    /// </summary>
    public int Column { get; }

    /// <summary>
    /// Gets a value indicating whether this tile is a blocked position.
    /// </summary>
    public bool IsBlocked { get; }

    /// <summary>
    /// Gets or sets a value indicating whether this tile is part of the current selection.
    /// </summary>
    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }

        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                foreach (CipherCellViewModel cell in CipherCells)
                {
                    cell.IsTileSelected = value;
                }
            }
        }
    }

    /// <summary>
    /// Gets or sets the 1-based order in which this tile was selected.
    /// </summary>
    public int SelectionOrder
    {
        get => _selectionOrder;
        set => SetProperty(ref _selectionOrder, value);
    }

    /// <summary>
    /// Gets the row the tile is shown in after rotating the board; the logical <see cref="Row"/> until it is rotated.
    /// </summary>
    public int DisplayRow
    {
        get => _displayRow;
        private set => SetProperty(ref _displayRow, value);
    }

    /// <summary>
    /// Gets the column the tile is shown in after rotating the board; the logical <see cref="Column"/> until it is
    /// rotated.
    /// </summary>
    public int DisplayColumn
    {
        get => _displayColumn;
        private set => SetProperty(ref _displayColumn, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether a hint points at this tile as the start of a word.
    /// </summary>
    public bool IsHintStart
    {
        get
        {
            return _isHintStart;
        }

        set
        {
            if (SetProperty(ref _isHintStart, value))
            {
                OnPropertyChanged(nameof(IsLit));
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a hint shows this tile as the second tile of a word.
    /// </summary>
    public bool IsHintNext
    {
        get
        {
            return _isHintNext;
        }

        set
        {
            if (SetProperty(ref _isHintNext, value))
            {
                OnPropertyChanged(nameof(IsLit));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a hint lights the tile (its start or second tile): the face shows the look's lit
    /// tile.
    /// </summary>
    public bool IsLit => IsHintStart || IsHintNext;

    /// <summary>
    /// Determines whether this tile is adjacent to another tile, by logical position: rotating the board never changes
    /// which tiles are adjacent.
    /// </summary>
    /// <param name="other">The other tile.</param>
    /// <returns><see langword="true"/> if the tiles are adjacent.</returns>
    public bool IsAdjacentTo(TileViewModel other)
    {
        if (other is null || (Row == other.Row && Column == other.Column))
        {
            return false;
        }

        return Math.Abs(Row - other.Row) <= 1 && Math.Abs(Column - other.Column) <= 1;
    }

    /// <summary>
    /// Moves the tile to where it is shown on a board turned clockwise by <paramref name="quarterTurns"/>.
    /// </summary>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="quarterTurns">The clockwise quarter turns.</param>
    internal void ShowRotated(int rows, int columns, int quarterTurns)
    {
        (int row, int column) = BoardRotation.ToDisplay(Row, Column, rows, columns, quarterTurns);
        DisplayRow = row;
        DisplayColumn = column;
    }

    /// <summary>
    /// Reveals letters on the tile: each cell whose letter is among <paramref name="letters"/> turns from its symbol to
    /// its letter.
    /// </summary>
    /// <param name="letters">The letters revealed, upper case.</param>
    /// <returns><see langword="true"/> if a cell of this tile was hidden and is now revealed.</returns>
    internal bool Reveal(IReadOnlyCollection<char> letters)
    {
        ArgumentNullException.ThrowIfNull(letters);
        bool changed = false;
        foreach (CipherCellViewModel cell in CipherCells)
        {
            if (cell.IsHidden && letters.Contains(cell.Letter))
            {
                cell.IsRevealed = true;
                changed = true;
            }
        }

        if (changed)
        {
            OnPropertyChanged(nameof(SpokenName));
            OnPropertyChanged(nameof(HasHiddenLetter));
        }

        return changed;
    }

    private static CipherCellViewModel[] CreateCells(string letters, TileDisplay display)
    {
        CipherBoard cipher = display.Cipher!;
        bool pair = letters.Length > 1;
        double symbolSize = pair ? display.PairSymbolSize : display.SymbolSize;
        double markSize = pair ? display.PairMarkSize : display.MarkSize;
        return [
            .. letters.Select(letter => new CipherCellViewModel(
                letter,
                cipher.Key.SymbolOf(letter),
                cipher.IsRevealed(letter),
                symbolSize,
                markSize,
                display.FontSize))
        ];
    }
}
