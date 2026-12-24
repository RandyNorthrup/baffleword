// <copyright file="ScapePickerView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Baffleword.App.ViewModels;

/// <summary>
/// The scape picker's dialog: a thumbnail card per scape a play style is offered, the chosen one marked, and Close.
/// Tab and the arrow keys (a controller's D-pad) move between the cards, Enter or Space picks one, Escape closes.
/// </summary>
public sealed partial class ScapePickerView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ScapePickerView"/> class.
    /// </summary>
    public ScapePickerView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Moves the focus to the chosen scape's card (the first card when none is chosen), or to Close when there are no
    /// cards, as keyboard or controller focus.
    /// </summary>
    /// <returns><see langword="true"/> when something in the picker took the focus.</returns>
    public bool FocusChosenCard()
    {
        int index = 0;
        if (DataContext is ScapePickerViewModel picker)
        {
            for (int i = 0; i < picker.Cards.Count; i++)
            {
                if (picker.Cards[i].IsChosen)
                {
                    index = i;
                    break;
                }
            }
        }

        if (ScapeCards.ContainerFromIndex(index) is ContentPresenter { Child: Button card } && card.Focus(NavigationMethod.Directional))
        {
            card.BringIntoView();
            return true;
        }

        return CloseButton.Focus(NavigationMethod.Directional);
    }
}
