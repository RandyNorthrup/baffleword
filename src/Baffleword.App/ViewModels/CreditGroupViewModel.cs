// <copyright file="CreditGroupViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.App.Credits;

/// <summary>
/// The credits of one category on the About screen.
/// </summary>
public sealed class CreditGroupViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreditGroupViewModel"/> class.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <param name="entries">The entries in display order.</param>
    public CreditGroupViewModel(CreditCategory category, IReadOnlyList<CreditEntryViewModel> entries)
    {
        Category = category;
        Entries = entries ?? throw new ArgumentNullException(nameof(entries));
    }

    /// <summary>
    /// Gets the category.
    /// </summary>
    public CreditCategory Category { get; }

    /// <summary>
    /// Gets the group heading.
    /// </summary>
    public string Title => GetTitle(Category);

    /// <summary>
    /// Gets the entries in display order.
    /// </summary>
    public IReadOnlyList<CreditEntryViewModel> Entries { get; }

    /// <summary>
    /// Gets the display heading for a category.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns>The heading.</returns>
    public static string GetTitle(CreditCategory category) => category switch
    {
        CreditCategory.Music => "Music",
        CreditCategory.Sound => "Sound Effects",
        CreditCategory.Art => "Art",
        CreditCategory.Font => "Fonts",
        CreditCategory.Data => "Data",
        _ => category.ToString(),
    };
}
