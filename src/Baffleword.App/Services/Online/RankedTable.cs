// <copyright file="RankedTable.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>A ranked table.</summary>
/// <param name="Entries">Verified public scores.</param>
public sealed record RankedTable(IReadOnlyList<RankedEntry> Entries);
