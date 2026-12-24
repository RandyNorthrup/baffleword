// <copyright file="SpellCast.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>An elemental word played on an Arcade board.</summary>
/// <param name="Word">The word that was traced.</param>
/// <param name="Element">Its spell family.</param>
/// <param name="Message">Brief feedback.</param>
/// <param name="FirstOnBoard">Whether this is the first cast of this word on this board.</param>
/// <param name="Countered">Whether the cast stopped weather.</param>
public sealed record SpellCast(string Word, string Element, string Message, bool FirstOnBoard, bool Countered);
