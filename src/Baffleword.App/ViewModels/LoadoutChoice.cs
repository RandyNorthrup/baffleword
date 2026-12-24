// <copyright file="LoadoutChoice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>A selectable slot or bank item in the loadout editor.</summary>
/// <param name="Name">Player-facing name.</param>
/// <param name="Icon">Game icon.</param>
/// <param name="Detail">Slot shortcut or in-bank quantity.</param>
/// <param name="Help">What the item does.</param>
/// <param name="Selected">Whether this is the slot being assigned.</param>
/// <param name="Choose">Selects this slot or equips this item.</param>
public sealed record LoadoutChoice(string Name, string Icon, string Detail, string Help, bool Selected, RelayCommand Choose)
{
    /// <summary>Gets the control's spoken name.</summary>
    public string Spoken => $"{Name}. {Detail}. {Help}";
}
