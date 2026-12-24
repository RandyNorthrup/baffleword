// <copyright file="DailyFinish.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

/// <summary>
/// What finishing a Daily attempt stored (<see cref="IDailyRepository.FinishAsync"/>).
/// </summary>
/// <param name="Recorded">
/// Whether the attempt was still being played and is now finished. <see langword="false"/> when there was no attempt
/// or it had already finished: a finished attempt is never overwritten.
/// </param>
/// <param name="Streak">The streak after the attempt: one day longer for a completed Daily of a new day.</param>
public sealed record DailyFinish(bool Recorded, DailyStreak Streak);
