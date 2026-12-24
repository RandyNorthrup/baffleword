// <copyright file="IntroCard.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The card that introduces an Arcade mechanic the first time a level or an Endless wave can bring it.
/// The same entries are the data the
/// Tileopedia and How to Play can show later.
/// </summary>
/// <param name="Id">The mechanic's id: a tile modifier's (<c>frozen</c>), an event's or a boss's.</param>
/// <param name="Name">The name the card shows, such as "Frozen tile".</param>
/// <param name="Does">What it does, in a sentence or two.</param>
/// <param name="Tip">How to beat it, or how to use it.</param>
/// <param name="Preview">The sprite sheet the card plays as its animated preview.</param>
/// <param name="Clue">A spoiler-free clue for an undiscovered spell.</param>
public sealed record IntroCard(string Id, string Name, string Does, string Tip, string Preview, string? Clue = null);
