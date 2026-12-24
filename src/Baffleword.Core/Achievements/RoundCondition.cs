// <copyright file="RoundCondition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// A per-round unlock condition: a <see cref="RoundCheck"/> with its thresholds, optionally limited to one board and
/// one play style.
/// </summary>
/// <param name="Check">The predicate to evaluate.</param>
/// <param name="Minimum">The threshold the check compares against (words, points, letters, percent or streak length).</param>
/// <param name="Seconds">The play-time window in seconds, for <see cref="RoundCheck.ValidWordsWithin"/>.</param>
/// <param name="Board">The board the round must be played on, or <see langword="null"/> for any board.</param>
/// <param name="Style">
/// The play style the round must be played in, or <see langword="null"/> for any style. The classic per-round feats
/// are limited to <see cref="PlayStyle.Tournament"/>, so untimed or hinted play never cheapens them.
/// </param>
public sealed record RoundCondition(
    RoundCheck Check,
    int Minimum = 0,
    int Seconds = 0,
    GameMode? Board = null,
    PlayStyle? Style = null);
