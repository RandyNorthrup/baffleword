// <copyright file="SetupChoiceViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// One option in a group of the Custom setup screen (a board, a timer or a minimum word length), shown as a chip the
/// player can pick with the pointer or the keyboard. Exactly one option of a group is selected.
/// </summary>
public sealed class SetupChoiceViewModel : ViewModelBase
{
    private readonly Action<SetupChoiceViewModel> _selected;
    private bool _isSelected;
    private bool _isEnabled = true;
    private string _detail;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupChoiceViewModel"/> class.
    /// </summary>
    /// <param name="value">The option's value: a board, minutes (0 for no timer) or a word length.</param>
    /// <param name="label">The chip's label, for example "5 min".</param>
    /// <param name="automationName">The chip's accessible name, for example "5-minute timer".</param>
    /// <param name="selected">Called when the player selects this option.</param>
    /// <param name="detail">A small second line, for example "Standard"; empty for none.</param>
    public SetupChoiceViewModel(int value, string label, string automationName, Action<SetupChoiceViewModel> selected, string detail = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationName);
        _selected = selected ?? throw new ArgumentNullException(nameof(selected));
        Value = value;
        Label = label;
        AutomationName = automationName;
        _detail = detail ?? string.Empty;
    }

    /// <summary>
    /// Gets the option's value.
    /// </summary>
    public int Value { get; }

    /// <summary>
    /// Gets the chip's label.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets the chip's accessible name.
    /// </summary>
    public string AutomationName { get; }

    /// <summary>
    /// Gets the chip's second line, for example "official" on the board's official word length; empty for none.
    /// </summary>
    public string Detail
    {
        get
        {
            return _detail;
        }

        internal set
        {
            if (SetProperty(ref _detail, value))
            {
                OnPropertyChanged(nameof(HasDetail));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the chip shows a second line.
    /// </summary>
    public bool HasDetail => Detail.Length > 0;

    /// <summary>
    /// Gets or sets a value indicating whether this option is selected. Selecting it deselects the rest of its group.
    /// </summary>
    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }

        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                _selected(this);
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the option may be picked for the current board.
    /// </summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        internal set => SetProperty(ref _isEnabled, value);
    }

    /// <summary>
    /// Selects or deselects the option without notifying its group, when the group itself changes the selection.
    /// </summary>
    /// <param name="selected">Whether the option is selected.</param>
    internal void SetSelectedQuietly(bool selected) => SetProperty(ref _isSelected, selected, nameof(IsSelected));
}
