// <copyright file="BoardStyleChoice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Avalonia.Media;
using Baffleword.Core.Arcade;

/// <summary>A selectable wardrobe entry and its source scenery.</summary>
/// <param name="Style">The reward.</param>
/// <param name="Status">Equipped, earned or the exact unlock requirement.</param>
/// <param name="Thumbnail">The world picture.</param>
public sealed record BoardStyleChoice(ArcadeCosmetic Style, string Status, IImage? Thumbnail);
