// <copyright file="ArcadeWord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A word an arcade session found.
/// </summary>
/// <param name="Word">The word, upper case, with its wildcards' letters.</param>
/// <param name="Points">The points it scored.</param>
/// <param name="PlayTime">The session's play time when it was found.</param>
public sealed record ArcadeWord(string Word, int Points, TimeSpan PlayTime);
