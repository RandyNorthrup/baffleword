// <copyright file="ArcadeCatalogDocument.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of <c>arcade.json</c>. Boards and modifier ids are strings here, so a bad value becomes a readable
/// validation problem instead of a parse failure.
/// </summary>
internal sealed record ArcadeCatalogDocument
{
    /// <summary>Gets the file format version.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Gets the worlds.</summary>
    public IReadOnlyList<WorldEntry>? Worlds { get; init; }

    /// <summary>Gets the Endless rules.</summary>
    public EndlessEntry? Endless { get; init; }

    /// <summary>Gets the tuning numbers.</summary>
    public TuningEntry? Tuning { get; init; }

    /// <summary>Gets the coins, the bank, the shop and the consumables.</summary>
    public EconomyEntry? Economy { get; init; }

    /// <summary>Gets the bosses its worlds' last levels bring.</summary>
    public IReadOnlyList<BossEntry>? Bosses { get; init; }
}
