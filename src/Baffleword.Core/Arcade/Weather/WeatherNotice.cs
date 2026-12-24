// <copyright file="WeatherNotice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a tick reports of an event: announced, started or ended, with when it starts and, for a Wind Gust, the line it
/// marks.
/// </summary>
/// <param name="Kind">The event.</param>
/// <param name="Phase">Where it stands.</param>
/// <param name="StartsAt">When it starts, in the session's play time.</param>
/// <param name="Line">A Wind Gust's row or column, picked when it is announced; otherwise <see langword="null"/>.</param>
public sealed record WeatherNotice(WeatherKind Kind, WeatherPhase Phase, TimeSpan StartsAt, WeatherLine? Line = null);
