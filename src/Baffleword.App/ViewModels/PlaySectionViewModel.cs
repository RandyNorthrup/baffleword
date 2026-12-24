// <copyright file="PlaySectionViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// One section of the Play hub: a play style with the setups it offers and the picker of the scape its rounds show.
/// </summary>
public sealed class PlaySectionViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlaySectionViewModel"/> class.
    /// </summary>
    /// <param name="title">The section title, the play style's name.</param>
    /// <param name="description">One line on what the play style is.</param>
    /// <param name="cards">The setups the section offers, in display order.</param>
    /// <param name="scape">The picker of the scape the style's rounds show (Casual and Custom share one).</param>
    public PlaySectionViewModel(string title, string description, IReadOnlyList<SetupCardViewModel> cards, ScapePickerViewModel scape)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(scape);

        Title = title;
        Description = description;
        Cards = cards;
        Scape = scape;
    }

    /// <summary>
    /// Gets the picker of the scape the section's rounds show.
    /// </summary>
    public ScapePickerViewModel Scape { get; }

    /// <summary>
    /// Gets the section title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the section description.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the setups the section offers.
    /// </summary>
    public IReadOnlyList<SetupCardViewModel> Cards { get; }

    /// <summary>
    /// Gets how many cards share a row: three, or fewer when the section has fewer, so its cards always fill the row.
    /// </summary>
    public int Columns => Math.Clamp(Cards.Count, 1, 3);
}
