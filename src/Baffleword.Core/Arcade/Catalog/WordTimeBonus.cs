// <copyright file="WordTimeBonus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The play time an Endless word adds: a word of <paramref name="Length"/> letters or more (up to the next entry's
/// length) adds <paramref name="Time"/>.
/// </summary>
/// <param name="Length">The shortest word length the entry covers.</param>
/// <param name="Time">The time a word of that length adds.</param>
public sealed record WordTimeBonus(int Length, TimeSpan Time);
