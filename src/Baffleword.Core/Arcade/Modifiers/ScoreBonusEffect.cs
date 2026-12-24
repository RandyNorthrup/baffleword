// <copyright file="ScoreBonusEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Adds points to the session's score on top of the word's own score; never negative.
/// </summary>
/// <param name="Points">The points to add.</param>
public sealed record ScoreBonusEffect(int Points) : ModifierEffect;
