// <copyright file="ArcadeBankItemViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Arcade;

/// <summary>
/// One consumable in the bank, as the Arcade hub lists it: its icon, name and how many the player holds.
/// </summary>
/// <param name="Consumable">The consumable.</param>
/// <param name="Count">How many the bank holds.</param>
public sealed record ArcadeBankItemViewModel(ConsumableDefinition Consumable, int Count)
{
    /// <summary>Gets the consumable's name.</summary>
    public string Name => Consumable.Name;

    /// <summary>Gets its icon's asset name.</summary>
    public string Icon => Consumable.Icon;

    /// <summary>Gets the count as shown, such as "×2".</summary>
    public string CountText => string.Create(CultureInfo.InvariantCulture, $"×{Count}");

    /// <summary>Gets what it does.</summary>
    public string Description => Consumable.Description;

    /// <summary>Gets the name a screen reader says for it.</summary>
    public string SpokenName => string.Create(CultureInfo.InvariantCulture, $"{Name}: {Count} in the bank. {Description}");
}
