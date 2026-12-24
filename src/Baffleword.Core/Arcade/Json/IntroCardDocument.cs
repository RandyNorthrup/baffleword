// <copyright file="IntroCardDocument.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The intro cards' JSON document, as written.
/// </summary>
internal sealed record IntroCardDocument
{
    /// <summary>Gets the format version.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Gets the cards.</summary>
    public IReadOnlyList<IntroCardEntry>? Cards { get; init; }
}
