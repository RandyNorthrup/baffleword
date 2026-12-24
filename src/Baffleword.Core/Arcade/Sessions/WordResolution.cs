// <copyright file="WordResolution.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a traced path spells (<see cref="WordResolver"/>).
/// </summary>
/// <param name="Status">Whether it is a valid new word, and if not, why not.</param>
/// <param name="Word">
/// The word, upper case: with its wildcards' letters when one is found, otherwise the traced letters with each wildcard
/// as <c>?</c>; empty for a rejected path.
/// </param>
/// <param name="WildcardLetters">The letter each wildcard on the path became, in path order; empty without a word.</param>
public sealed record WordResolution(ArcadeWordStatus Status, string Word, IReadOnlyList<char> WildcardLetters);
