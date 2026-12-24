// <copyright file="MathTileViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Models;

/// <summary>One traceable face and its position in a math path.</summary>
/// <param name="cell">The board cell.</param>
/// <param name="letters">Whether the board shows letters, each worth its place in the alphabet.</param>
public sealed class MathTileViewModel(BoardCell cell, bool letters) : ViewModelBase
{
    private int _step;
    private bool _hint;

    /// <summary>Gets the board cell.</summary>
    public BoardCell Cell { get; } = cell;

    /// <summary>Gets the letter value for Word Sums.</summary>
    public string ValueLabel { get; } = letters && !cell.IsBlocked ? cell.Letter.Sum(c => c - 'A' + 1).ToString(CultureInfo.CurrentCulture) : string.Empty;

    /// <summary>Gets a value indicating whether this tile is part of the path.</summary>
    public bool Selected => Step > 0;

    /// <summary>Gets the spoken name, including coordinates.</summary>
    public string SpokenName
    {
        get
        {
            string face = Cell.Letter switch { "+" => "plus", "−" => "minus", "×" => "times", "÷" => "divided by", "=" => "equals", "" => "blocked", _ => Cell.Letter };
            return $"Row {Cell.Row + 1}, column {Cell.Column + 1}, {face}{(Selected ? $", step {Step}" : string.Empty)}{(Hint ? ", hint" : string.Empty)}";
        }
    }

    /// <summary>Gets or sets the one-based trace order, or zero for an unused tile.</summary>
    public int Step
    {
        get
        {
            return _step;
        }

        set
        {
            if (SetProperty(ref _step, value))
            {
                OnPropertyChanged(nameof(Selected));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether the tile starts a hinted path.</summary>
    public bool Hint
    {
        get
        {
            return _hint;
        }

        set
        {
            if (SetProperty(ref _hint, value))
            {
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }
}
