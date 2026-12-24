// <copyright file="HowToPlaySectionViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;

/// <summary>
/// One section of the How to Play guide, shown when its tab is chosen.
/// </summary>
public sealed class HowToPlaySectionViewModel : ViewModelBase
{
    private bool _isSelected;

    /// <summary>
    /// Initializes a new instance of the <see cref="HowToPlaySectionViewModel"/> class.
    /// </summary>
    /// <param name="title">The section's title, on its tab.</param>
    /// <param name="blocks">The section's headings, paragraphs and lists.</param>
    /// <param name="select">Shows the section.</param>
    public HowToPlaySectionViewModel(string title, IReadOnlyList<HowToPlayBlock> blocks, Action<HowToPlaySectionViewModel> select)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(select);
        Title = title;
        Blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        SelectCommand = new RelayCommand(() => select(this));
    }

    /// <summary>
    /// Gets the section's title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the section's headings, paragraphs and lists, in order.
    /// </summary>
    public IReadOnlyList<HowToPlayBlock> Blocks { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the section is the one shown.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>
    /// Gets the command that shows the section.
    /// </summary>
    public ICommand SelectCommand { get; }
}
