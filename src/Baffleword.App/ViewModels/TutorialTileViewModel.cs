// <copyright file="TutorialTileViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// A tile of the tracing tutorial's board.
/// </summary>
public sealed class TutorialTileViewModel : ViewModelBase
{
    private string _letter;
    private bool _isSelected;
    private bool _isLit;

    /// <summary>
    /// Initializes a new instance of the <see cref="TutorialTileViewModel"/> class.
    /// </summary>
    /// <param name="letter">The tile's letter.</param>
    /// <param name="row">The tile's row.</param>
    /// <param name="column">The tile's column.</param>
    public TutorialTileViewModel(string letter, int row, int column)
    {
        _letter = letter;
        Row = row;
        Column = column;
    }

    /// <summary>Gets the tile's row.</summary>
    public int Row { get; }

    /// <summary>Gets the tile's column.</summary>
    public int Column { get; }

    /// <summary>Gets the letter and position announced for keyboard tracing.</summary>
    public string SpokenName => $"{Letter}, row {Row + 1}, column {Column + 1}";

    /// <summary>Gets or sets the tile's letter (a rotation moves the letters).</summary>
    public string Letter
    {
        get
        {
            return _letter;
        }

        set
        {
            if (SetProperty(ref _letter, value))
            {
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether the tile is in the trace.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Gets or sets a value indicating whether the coach mark lights the tile.</summary>
    public bool IsLit
    {
        get => _isLit;
        set => SetProperty(ref _isLit, value);
    }
}
