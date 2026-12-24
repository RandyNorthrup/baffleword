// <copyright file="StatisticsFilterViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;

/// <summary>
/// One tab of the Statistics screen's filters: a play style or a board (by its enum value), or "all" of them.
/// </summary>
public sealed class StatisticsFilterViewModel : ViewModelBase
{
    private bool _isSelected;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatisticsFilterViewModel"/> class.
    /// </summary>
    /// <param name="value">The play style or board as its enum value, or <see langword="null"/> for all.</param>
    /// <param name="label">The tab label.</param>
    /// <param name="select">Called when the tab is chosen.</param>
    public StatisticsFilterViewModel(int? value, string label, Action<StatisticsFilterViewModel> select)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(select);
        Value = value;
        Label = label;
        SelectCommand = new RelayCommand(() => select(this));
    }

    /// <summary>
    /// Gets the play style or board as its enum value, or <see langword="null"/> for all.
    /// </summary>
    public int? Value { get; }

    /// <summary>
    /// Gets the tab label.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets a value indicating whether the tab is the chosen one.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>
    /// Gets the command that chooses the tab.
    /// </summary>
    public ICommand SelectCommand { get; }
}
