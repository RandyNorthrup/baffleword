// <copyright file="RankedTrace.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A scored word's original tile positions and monotonic time.</summary>
/// <param name="Path">Unrotated tile indices.</param>
/// <param name="ElapsedMs">Elapsed milliseconds.</param>
public sealed record RankedTrace(int[] Path, int ElapsedMs);
