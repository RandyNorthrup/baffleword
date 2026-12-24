// <copyright file="RankedReceipt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A verified result.</summary>
/// <param name="Points">Recomputed points.</param>
/// <param name="Words">Verified word count.</param>
/// <param name="UnderReview">Whether the score awaits review.</param>
public sealed record RankedReceipt(int Points, int Words, bool UnderReview);
